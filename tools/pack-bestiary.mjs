// Each row in the atlas is a whole animation frame. Each cell is a 2x2 block.
import { execFileSync } from 'node:child_process'
import { mkdirSync, readFileSync } from 'node:fs'
import { dirname, resolve } from 'node:path'

const output = resolve(process.argv[2] || 'obj/bestiary-export', 'Content/NPCs')
const atlas = JSON.parse(readFileSync(new URL('./bestiary-grid.json', import.meta.url), 'utf8'))

for (const { path, colors, frames } of Object.values(atlas)) {
  const width = frames[0][0].length
  const height = frames[0].length
  if (frames.length !== 4 || new Set(frames.map(f => f.join(''))).size !== 4)
    throw Error(path + ' needs four distinct poses')
  const pixels = Buffer.alloc(width * height * frames.length * 4)
  const palette = new Map([['.', 0]])
  for (const [name, hex] of Object.entries(colors)) {
    if (!/^#[0-9a-f]{6}$/i.test(hex)) throw Error(path + ' invalid colour ' + hex)
    palette.set(name, parseInt(hex.slice(1) + 'ff', 16))
  }
  for (const [frame, grid] of frames.entries()) {
    if (grid.length !== height || grid.some(line => line.length !== width))
      throw Error(path + ' invalid frame size at ' + frame)
    for (const [y, line] of grid.entries()) {
      for (let x = 0; x < width; x++) {
        const rgba = palette.get(line[x])
        if (rgba === undefined) throw Error(path + ' unknown palette entry ' + line[x])
        pixels.writeUInt32BE(rgba, 4 * ((frame * height + y) * width + x))
      }
    }
  }
  const png = resolve(output, path + '.png')
  mkdirSync(dirname(png), { recursive: true })
  execFileSync('magick', [
    '-size', width + 'x' + height * frames.length, '-depth', '8', 'rgba:-',
    '-sample', '200%', '-strip', 'PNG32:' + png
  ], { input: pixels })
  console.log(path, width * 2 + 'x' + height * 2, frames.length + ' frames')
}
