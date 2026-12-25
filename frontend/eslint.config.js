import tseslint from 'typescript-eslint';
import reactHooks from 'eslint-plugin-react-hooks';
import { readdirSync, existsSync } from 'node:fs';

// Features live in src/features/<name>. Each one may import from shared/, never from another feature.
const featuresDir = new URL('./src/features/', import.meta.url);
const features = existsSync(featuresDir)
  ? readdirSync(featuresDir, { withFileTypes: true }).filter((d) => d.isDirectory()).map((d) => d.name)
  : [];

// All text that people read comes from src/shared/i18n/locales, so that it exists in every language.
const useKey = 'Text for people comes from a translation key: t(\'feature.screen.item\').';
// Any letter of any script. A web address is the same in every language.
const LETTERS = '/^(?!\\s*(https?:|\\x2fapi\\x2f))[^]*\\p{L}/u';
const textProps = '/^(placeholder|title|alt|label|text|hint|error|message|confirmLabel|cancelLabel|aria-label|aria-description|aria-valuetext|aria-roledescription)$/';
const textCalls = '/^set\\w*(Error|Message|Msg|Notice)$/';
const hardcodedText = [
  `JSXText[value=${LETTERS}]`,
  `JSXAttribute[name.name=${textProps}] > Literal[value=${LETTERS}]`,
  ...[`JSXAttribute[name.name=${textProps}]`, ':matches(JSXElement, JSXFragment)'].flatMap((parent) =>
    ['', '> ConditionalExpression', '> LogicalExpression'].flatMap((between) => [
      `${parent} > JSXExpressionContainer ${between} > Literal[value=${LETTERS}]`,
      `${parent} > JSXExpressionContainer ${between} > TemplateLiteral > TemplateElement[value.raw=${LETTERS}]`,
    ]),
  ),
  ...['', '> ConditionalExpression', '> LogicalExpression'].flatMap((between) => [
    `CallExpression[callee.name=${textCalls}] ${between} > Literal[value=${LETTERS}]`,
    `CallExpression[callee.name=${textCalls}] ${between} > TemplateLiteral > TemplateElement[value.raw=${LETTERS}]`,
  ]),
].map((selector) => ({ selector, message: useKey }));
const browserDialogs = {
  selector: ':matches(CallExpression[callee.name=/^(alert|confirm|prompt)$/], CallExpression[callee.object.name="window"][callee.property.name=/^(alert|confirm|prompt)$/])',
  message: 'The browser writes the buttons of this window in its own language. Use ConfirmDialog or Toast.',
};

// The browser database of the demo. MIG-03 deletes it. Screens use the hooks in src/features.
const browserDatabase = {
  group: ['**/services/db', '**/services/authService'],
  message: 'Use a hook from src/features/<name>/hooks.ts. The browser database is only for src/demo.',
};

export default tseslint.config(
  { ignores: ['build', 'dist', 'dist-demo', 'coverage', 'playwright-report', 'test-results', 'src/shared/api/schema.d.ts'] },
  ...tseslint.configs.recommended,
  {
    files: ['src/**/*.{ts,tsx}'],
    plugins: { 'react-hooks': reactHooks },
    rules: {
      'react-hooks/rules-of-hooks': 'error',
      'react-hooks/exhaustive-deps': 'error',
    },
  },
  {
    files: ['src/**/*.tsx'],
    ignores: ['src/__tests__/**'],
    rules: { 'no-restricted-syntax': ['error', ...hardcodedText, browserDialogs] },
  },
  {
    rules: {
      '@typescript-eslint/no-unused-vars': ['error', { argsIgnorePattern: '^_', varsIgnorePattern: '^_' }],
    },
  },
  {
    files: ['src/**/*.{ts,tsx}'],
    ignores: ['src/demo/**', 'src/services/**', 'src/server/**', 'src/__tests__/**'],
    rules: { 'no-restricted-imports': ['error', { patterns: [browserDatabase] }] },
  },
  ...features.map((name) => ({
    files: [`src/features/${name}/**/*.{ts,tsx}`],
    rules: {
      'no-restricted-imports': ['error', {
        patterns: [
          browserDatabase,
          ...features
            .filter((other) => other !== name)
            .map((other) => ({
              group: [`**/features/${other}`, `**/features/${other}/**`, `../${other}`, `../${other}/**`, `../../${other}/**`],
              message: 'A feature must not import from another feature. Move shared code to src/shared/.',
            })),
        ],
      }],
    },
  })),
);
