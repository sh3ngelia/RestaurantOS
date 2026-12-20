/// <reference types="vite/client" />

interface ImportMetaEnv {
  /** Origin of the RestaurantOS API, e.g. https://localhost:7219 */
  readonly VITE_API_URL?: string
  /** "true" shows the one-click demo sign-in on the login page. */
  readonly VITE_DEMO_MODE?: string
}

interface ImportMeta {
  readonly env: ImportMetaEnv
}
