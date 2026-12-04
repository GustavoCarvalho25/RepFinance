/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** Base URL of the API in production. Empty in development (the Vite proxy handles /api). */
  readonly VITE_API_URL?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
