/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** Set to '1' for self-contained demo builds (fetch mocked, hash routing). */
  readonly VITE_DEMO?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
