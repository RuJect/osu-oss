import { api, latest } from '../src/releases.ts'
import { mkdir, writeFile, rm } from 'node:fs/promises'
import { posix as path } from 'node:path'
import { promisify } from 'node:util'
import { execFile } from 'node:child_process'

const repo = 'https://git.ruject.fun/RuJect/osu-oss'
const root = 'src/content/docs/wiki'
const base = (process.env.BASE || '/').replace(/\/$/, '')

async function get(url: string) {
  return (
    await promisify(execFile)('curl', ['-fsSL', '--retry', '3', '--max-time', '60', url], {
      maxBuffer: 10e6,
    })
  ).stdout
}

async function collect(dir: string): Promise<string[]> {
  const entries: { type: string; path: string }[] = JSON.parse(
    await get('https://git.ruject.fun/api/v1/repos/RuJect/osu-oss/contents/' + dir),
  )
  return (
    await Promise.all(
      entries.map((entry) => (entry.type === 'dir' ? collect(entry.path) : [entry.path])),
    )
  ).flat()
}

function rewriteUrl(source: string, href: string) {
  if (/^(?:[a-z][a-z\d+.-]*:|\/|#)/i.test(href)) return href
  const match = href.match(/^([^#]+)(#.*)?$/)
  if (!match) return href
  const [, file, hash = ''] = match
  const target = path.join(path.dirname(source), file)
  if (target.startsWith('docs/')) {
    if (target.endsWith('.md')) {
      const slug = target
        .slice(5, -3)
        .replace(/README$/, 'index')
        .toLowerCase()
        .replace(/(^|\/)index$/, '$1')
        .replace(/([^/])$/, '$1/')
      return `${base}/wiki/${slug}${hash}`
    }
    return `${repo}/raw/branch/master/${target}${hash}`
  }
  return `${repo}/src/branch/master/${target}${hash}`
}

const pages = (await collect('docs')).filter((page) => page.endsWith('.md'))
if (!pages.includes('docs/README.md')) throw Error('Missing wiki index')
await rm(root, { recursive: true, force: true })
while (pages.length) {
  await Promise.all(
    pages.splice(0, 5).map(async (page) => {
      const raw = await get(repo + '/raw/branch/master/' + page)
      const title = raw.match(/^# (.+)$/m)?.[1] || path.basename(page, '.md')
      const body = raw
        .replace(/^# .+\r?\n/, '')
        .replace(
          /(!?\[[^\]]*\]\()([^)\s]+)((?:\s+"[^"]*")?\))/g,
          (match, start, href, end) => start + rewriteUrl(page, href) + end,
        )
        .replace(
          /(\b(?:src|href)=["'])([^"']+)(["'])/g,
          (match, start, href, end) => start + rewriteUrl(page, href) + end,
        )
      const file =
        root +
        '/' +
        page
          .slice(5, -3)
          .replace(/README$/, 'index')
          .toLowerCase() +
        '.md'
      await mkdir(path.dirname(file), { recursive: true })
      await writeFile(file, '---\ntitle: ' + JSON.stringify(title) + '\n---\n' + body)
      console.log(file)
    }),
  )
}
await writeFile('src/nightly.json', JSON.stringify(latest(JSON.parse(await get(api)))))
