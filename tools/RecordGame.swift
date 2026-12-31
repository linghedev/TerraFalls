import AppKit
import AVFoundation
import CoreGraphics
import Foundation
import ScreenCaptureKit

// Only the single tModLoader client found by record.sh is an eligible source.
struct CaptureError: LocalizedError {
    let message: String
    init(_ message: String) { self.message = message }
    var errorDescription: String? { message }
}

final class Recorder: NSObject, SCRecordingOutputDelegate, SCStreamDelegate {
    let events = AsyncThrowingStream<String, Error>.makeStream()
    func recordingOutputDidStartRecording(_ output: SCRecordingOutput) {
        events.continuation.yield("started")
    }
    func recordingOutputDidFinishRecording(_ output: SCRecordingOutput) {
        events.continuation.yield("finished")
        events.continuation.finish()
    }
    func recordingOutput(_ output: SCRecordingOutput, didFailWithError error: Error) {
        events.continuation.finish(throwing: error)
    }
    func stream(_ stream: SCStream, didStopWithError error: Error) {
        events.continuation.finish(throwing: error)
    }
}

@main @MainActor struct RecordGame {
    static func main() async {
        NSApplication.shared.setActivationPolicy(.prohibited)
        do { try await record() }
        catch {
            FileHandle.standardError.write(Data("录制失败：\(error.localizedDescription)\n".utf8))
            exit(1)
        }
    }

    static func record() async throws {
        let args = CommandLine.arguments
        guard args.count == 4, let pid = Int32(args[1]), let seconds = Int(args[2]),
              (1...600).contains(seconds) else { throw CaptureError("通过 ./record.sh 秒数 启动，支持 1–600 秒。") }
        guard CGPreflightScreenCaptureAccess() else { throw CaptureError("当前终端没有屏幕录制权限。请检查系统设置中的屏幕与系统音频录制权限。") }
        let content = try await SCShareableContent.excludingDesktopWindows(true, onScreenWindowsOnly: true)
        let matches = content.windows.filter { w in
            w.owningApplication?.processID == pid && w.windowLayer == 0 &&
            w.frame.width >= 480 && w.frame.height >= 300
        }
        guard matches.count == 1, let game = matches.first else {
            throw CaptureError("找到 \(matches.count) 个候选游戏窗口，需要唯一且未最小化的 tModLoader 窗口。")
        }
        let filter = SCContentFilter(desktopIndependentWindow: game)
        let config = SCStreamConfiguration()
        let scale = CGFloat(filter.pointPixelScale)
        let size = filter.contentRect.size
        guard let trim = Int(ProcessInfo.processInfo.environment["TRIM_TOP"] ?? "0"),
              (0...80).contains(trim) else { throw CaptureError("TRIM_TOP 需为 0–80 之间的整数。") }
        let region = CGRect(x: 0, y: CGFloat(trim), width: size.width, height: size.height - CGFloat(trim))
        if trim > 0 { config.sourceRect = region }
        config.width = Int(region.width * scale) / 2 * 2
        config.height = Int(region.height * scale) / 2 * 2
        config.minimumFrameInterval = CMTime(value: 1, timescale: 60)
        config.ignoreShadowsSingleWindow = true
        config.includeChildWindows = false
        config.showsCursor = false
        config.capturesAudio = true
        config.captureMicrophone = false
        config.sampleRate = 48000
        config.channelCount = 2
        let file = SCRecordingOutputConfiguration()
        file.outputURL = URL(fileURLWithPath: args[3])
        guard !FileManager.default.fileExists(atPath: args[3]) else { throw CaptureError("文件已存在。") }
        file.videoCodecType = .h264
        file.outputFileType = .mp4
        let recorder = Recorder()
        let stream = SCStream(filter: filter, configuration: config, delegate: recorder)
        let output = SCRecordingOutput(configuration: file, delegate: recorder)
        try stream.addRecordingOutput(output)
        print("tModLoader pid=\(pid), window=\(game.windowID), \(config.width) × \(config.height), \(seconds)s")
        try await stream.startCapture()
        var events = recorder.events.stream.makeAsyncIterator()
        guard try await events.next() == "started" else { throw CaptureError("录制没有开始。") }
        print("开始录制游戏窗口和应用音频")
        let stop = Task {
            do {
                try await Task.sleep(for: .seconds(seconds))
                try await stream.stopCapture()
            } catch { recorder.events.continuation.finish(throwing: error) }
        }
        defer { stop.cancel() }
        guard try await events.next() == "finished" else { throw CaptureError("文件未完成封装。") }
        print(file.outputURL.path)
        try await check(file.outputURL)
    }

    static func check(_ url: URL) async throws {
        let asset = AVURLAsset(url: url)
        guard let video = try await asset.loadTracks(withMediaType: .video).first else {
            throw CaptureError("未检测到视频轨。")
        }
        let duration = try await asset.load(.duration).seconds
        let fps = try await video.load(.nominalFrameRate)
        print(String(format: "%.2f 秒，视频轨 %.1f fps", duration, fps))
        guard let audio = try await asset.loadTracks(withMediaType: .audio).first else {
            print("没有检测到音轨。")
            return
        }
        let reader = try AVAssetReader(asset: asset)
        let pcm = AVAssetReaderTrackOutput(track: audio, outputSettings: [
            AVFormatIDKey: kAudioFormatLinearPCM, AVLinearPCMBitDepthKey: 16, AVLinearPCMIsFloatKey: false
        ])
        reader.add(pcm)
        guard reader.startReading() else { print("无法读取音轨。"); return }
        while let sample = pcm.copyNextSampleBuffer() {
            guard let data = sample.dataBuffer else { continue }
            let length = CMBlockBufferGetDataLength(data)
            var samples = [Int16](repeating: 0, count: length / 2)
            guard CMBlockBufferCopyDataBytes(data, atOffset: 0, dataLength: length, destination: &samples) == 0 else {
                print("音轨解码失败。")
                return
            }
            if samples.contains(where: { $0.magnitude > 32 }) {
                print("已检测到音频信号。")
                return
            }
        }
        print(reader.status == .completed ? "音轨静音或电平很低，请检查游戏音量和窗口焦点。" : "无法完成音频检查。")
    }
}
