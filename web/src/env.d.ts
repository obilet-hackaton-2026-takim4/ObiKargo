/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** Base URL of the ObiKargo API. Empty or unset means same origin. */
  readonly VITE_API_BASE_URL?: string
  /** Public site origin for links that open in a new tab. Set only by the mobile app build. */
  readonly VITE_SITE_URL?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
