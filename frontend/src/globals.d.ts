/// <reference types="vite/client" />

/**
 * True only in the demo build (bun run dev, bun run build:demo). The bundlers replace it with
 * a plain true or false, so demo people and codes are not part of the normal build.
 */
declare const __DEMO__: boolean;
