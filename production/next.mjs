// Read-only preview. No task is claimed, scheduled or executed here.
import { readFileSync, statSync } from 'node:fs'
import { dirname, join } from 'node:path'
import { fileURLToPath } from 'node:url'

const here = dirname(fileURLToPath(import.meta.url))
const { batch, tasks } = JSON.parse(readFileSync(join(here, 'queue.json'), 'utf8'))
const byId = new Map(tasks.map(t => [t.id, t]))
const states = new Set(['queued', 'working', 'blocked', 'review', 'done'])
const nameOK = name => typeof name === 'string' && /^[\w-][\w.-]*$/.test(name)
const requireThat = (test, message) => {
  if (!test) throw new Error(message)
}
requireThat(tasks.length && byId.size === tasks.length, '队列为空或有重复任务')
const checked = new Set()
const visiting = new Set()
function check(id) {
  if (checked.has(id)) return
  const t = byId.get(id)
  requireThat(t && nameOK(id), '任务不存在或名称无效 ' + id)
  requireThat(!visiting.has(id), '循环依赖 ' + id)
  visiting.add(id)
  requireThat(states.has(t.state) && t.title && t.work && t.check, '任务定义不完整 ' + id)
  requireThat(Array.isArray(t.files) && t.files.length && t.files.every(nameOK), '缺少有效的交付文件名 ' + id)
  requireThat(Array.isArray(t.needs), '缺少依赖列表 ' + id)
  t.needs.forEach(check)
  if (['working', 'review', 'done'].includes(t.state)) {
    requireThat(t.needs.every(dep => byId.get(dep).state === 'done'), '前置任务未通过 ' + id)
    requireThat(nameOK(t.run), '缺少有效的运行编号 ' + id)
  }
  if (t.state === 'blocked') requireThat(t.reason?.trim(), '未说明阻塞原因 ' + id)
  if (['review', 'done'].includes(t.state)) {
    for (const file of ['report.md', ...t.files]) {
      const path = join(here, '..', 'recordings', 'production', id, t.run, file)
      const info = statSync(path, { throwIfNoEntry: false })
      requireThat(info?.isFile() && info.size > 0, '证据缺失或为空 ' + path)
    }
  }
  visiting.delete(id)
  checked.add(id)
}
tasks.forEach(t => check(t.id))
const active = tasks.filter(t => t.state === 'working')
requireThat(active.length <= 1, '多个任务同时写入，请先核查运行记录')
const ready = tasks.filter(t => t.state === 'queued' && t.needs.every(dep => byId.get(dep).state === 'done'))
const waiting = tasks.filter(t => ['blocked', 'review'].includes(t.state))
const action = active.length ? 'inspect' : ready.length ? 'next' : waiting.length ? 'wait' : 'complete'
console.log(JSON.stringify({
  batch, action,
  task: active[0] ?? ready[0] ?? null,
  ready: ready.map(t => t.id),
  waiting: waiting.map(({ id, state, reason }) => ({ id, state, reason }))
}, null, 2))
