import { api, latest } from './releases'
import snapshot from './nightly.json'
const button = document.querySelector<HTMLAnchorElement>('#download')!
const picker = document.querySelector<HTMLDetailsElement>('#platforms')!
button.onclick = (e) => {
  if (button.hash === '#platforms') {
    e.preventDefault()
    picker.open = !picker.open
  }
}
document.addEventListener('click', (e) => {
  const target = e.target as Node
  if (!picker.contains(target) && !button.contains(target)) picker.open = false
})
async function detect() {
  const ua = navigator.userAgent
  const hints = (
    navigator as Navigator & {
      userAgentData?: { getHighEntropyValues(keys: string[]): Promise<{ architecture: string }> }
    }
  ).userAgentData
  const arch = (await hints?.getHighEntropyValues(['architecture']).catch(() => undefined))
    ?.architecture
  if (/Android/.test(ua)) return 'Android · debug'
  if (/iPhone|iPad|iPod/.test(ua) || (/Macintosh/.test(ua) && navigator.maxTouchPoints > 1))
    return ''
  if (/Macintosh/.test(ua))
    return arch === 'arm' ? 'macOS · Apple Silicon' : arch === 'x86' ? 'macOS · Intel' : ''
  if (arch === 'arm' || /arm|aarch64|i686/i.test(ua)) return ''
  return /Windows/.test(ua) ? 'Windows' : /Linux/.test(ua) ? 'Linux' : ''
}
async function init() {
  const os = await detect()
  function render({ links, version }: { links: Record<string, string>; version: string }) {
    button.href = links[os] || '#platforms'
    button.querySelector('strong')!.textContent = links[os]
      ? 'Download for ' + os.split(' ·')[0]
      : 'Choose platform'
    document.querySelector('code')!.textContent = version
    document.querySelector('#list')!.replaceChildren(
      ...Object.entries(links).map(([name, url]) => {
        const a = document.createElement('a')
        a.href = url
        a.textContent = name
        return a
      }),
    )
  }
  render(snapshot)
  try {
    const result = await fetch(api)
    if (result.ok) render(latest(await result.json()))
  } catch {
    /* Keep the build-time links when GitHub is unavailable. */
  }
}
init()
