export const api = 'https://api.github.com/repos/RuJect/osu-oss/releases?per_page=30'
export const platforms = {
  Windows: 'osuoss-setup.exe',
  Linux: 'osuoss.AppImage',
  'macOS · Apple Silicon': 'osuoss.app.Apple.Silicon.zip',
  'macOS · Intel': 'osuoss.app.Intel.zip',
  'Android · debug': 'osuoss-android-arm64-debug.apk',
}
type Release = {
  draft: boolean
  tag_name: string
  published_at: string
  assets: { name: string; browser_download_url: string }[]
}
export function latest(data: Release[]) {
  const release = data
    .filter((r) => !r.draft && /nightly/i.test(r.tag_name))
    .sort((a, b) => b.published_at.localeCompare(a.published_at))[0]
  if (!release) throw Error('No nightly')
  const links: Record<string, string> = {}
  for (const [os, name] of Object.entries(platforms)) {
    const asset = release.assets.find((a) => a.name === name)
    if (asset) links[os] = asset.browser_download_url
  }
  return { version: release.tag_name, links }
}
