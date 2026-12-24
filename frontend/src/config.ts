import appConfig from '../app.config.json';

/** The product name. app.config.json is the only place where it is written. */
export const APP_NAME: string = appConfig.name;

/** The name in a form that is safe for file names, such as an export. */
export const APP_SLUG: string = APP_NAME.toLowerCase().replace(/[^a-z0-9]+/g, '-');
