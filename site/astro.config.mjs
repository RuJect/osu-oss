import { defineConfig } from 'astro/config'
import starlight from '@astrojs/starlight'
import { remarkAlert } from 'remark-github-blockquote-alert'
export default defineConfig({
  site: process.env.SITE,
  base: process.env.BASE || '/',
  trailingSlash: 'always',
  markdown: {
    remarkPlugins: [remarkAlert],
  },
  integrations: [
    starlight({
      title: 'osu!oss',
      logo: { src: './src/logo.svg' },
      favicon: '/brand/osu-oss.png',
      customCss: ['./src/wiki.css'],
      sidebar: [{ label: 'Wiki', autogenerate: { directory: 'wiki' } }],
    }),
  ],
})
