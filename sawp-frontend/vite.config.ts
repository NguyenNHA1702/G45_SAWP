import react from '@vitejs/plugin-react'
import { defineConfig, type Plugin } from 'vite'

// The development-only Tab fill helper reads a `data-dev-fill="…"` attribute on some text boxes
// (docs/dev-tab-fill-fields.md). The helper itself is never in a production build (main.tsx loads it only when
// import.meta.env.DEV is true), but the attributes are plain JSX, so they would be. This plugin removes them.
const DEV_FILL_ATTRIBUTE_NAME = 'data-dev-fill'

// One JSX attribute `data-dev-fill="…"` with the white space in front of it, as written in the .tsx files.
// Matches: ` data-dev-fill="4D"`, `\n              data-dev-fill="https://www.youtube.com/watch?v=uMqx8NNT4xY"`.
// Does not match: `data-dev-fillable` (another name), `data-dev-fill={value}` (an expression; the build check below
// refuses it so that it is written as a plain string instead).
const DEV_FILL_JSX_ATTRIBUTE = /\s+data-dev-fill="[^"]*"/g

function stripDevFillAttributes(): Plugin {
  return {
    name: 'sawp-strip-dev-fill-attributes',
    // Only `vite build`; the development server keeps the attributes for the helper
    apply: 'build',
    // Before the JSX is compiled, while the attribute is still written as in the .tsx file
    enforce: 'pre',
    transform(code, id) {
      const isOurTsx = id.endsWith('.tsx') && !id.includes('node_modules')
      if (!isOurTsx || !code.includes(DEV_FILL_ATTRIBUTE_NAME)) return null
      return { code: code.replace(DEV_FILL_JSX_ATTRIBUTE, ''), map: null }
    },
    generateBundle(_options, bundle) {
      for (const [fileName, output] of Object.entries(bundle)) {
        const text = output.type === 'chunk' ? output.code : String(output.source)
        if (text.includes(DEV_FILL_ATTRIBUTE_NAME)) {
          this.error(`${fileName} still contains ${DEV_FILL_ATTRIBUTE_NAME}: write it as ${DEV_FILL_ATTRIBUTE_NAME}="…" so the build can remove it.`)
        }
      }
    },
  }
}

// https://vite.dev/config/
export default defineConfig({
  plugins: [react(), stripDevFillAttributes()],
  server: {
    proxy: {
      '/api': {
        target: 'http://localhost:5299',
        changeOrigin: true,
        secure: false,
      },
    },
  },
})
