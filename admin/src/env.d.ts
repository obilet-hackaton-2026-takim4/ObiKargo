interface ImportMetaEnv {
  /** Base URL of the API. Empty/undefined = same origin (Vite dev proxy). */
  readonly VITE_API_BASE_URL?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
