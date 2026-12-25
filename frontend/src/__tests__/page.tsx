import { act, type ReactNode } from 'react';
import { createRoot } from 'react-dom/client';
import { QueryClientProvider } from '@tanstack/react-query';
import { createMemoryRouter } from 'react-router';
import { RouterProvider } from 'react-router/dom';
import { vi } from 'vitest';
import { routes } from '../app/routes';
import { createQueryClient, forgetWithPerson } from '../shared/query/queryClient';

vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true);
vi.stubGlobal('scrollTo', () => {});

/** Draws something with the queries of the app, and finds and uses the controls in it by their text. */
export async function show(content: ReactNode) {
  const element = document.body.appendChild(document.createElement('div'));
  const root = createRoot(element);
  const queries = createQueryClient();
  const stopForgetting = forgetWithPerson(queries);
  await act(async () => root.render(<QueryClientProvider client={queries}>{content}</QueryClientProvider>));

  const button = (text: string) => [...element.querySelectorAll('button')].find((b) => b.textContent?.trim() === text)!;
  const field = (label: string): HTMLInputElement => {
    const found = [...element.querySelectorAll('label')].find((l) => l.textContent?.trim() === label);
    return (found?.querySelector('input') ?? element.querySelector<HTMLInputElement>(`[id="${found?.htmlFor}"]`))!;
  };
  return {
    element,
    button,
    field,
    text: () => element.textContent ?? '',
    press: (target: HTMLElement) => act(async () => target.click()),
    type: (input: HTMLInputElement, value: string) =>
      act(async () => {
        Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')!.set!.call(input, value);
        input.dispatchEvent(new Event('input', { bubbles: true }));
      }),
    choose: (input: HTMLSelectElement, value: string) =>
      act(async () => {
        Object.getOwnPropertyDescriptor(HTMLSelectElement.prototype, 'value')!.set!.call(input, value);
        input.dispatchEvent(new Event('change', { bubbles: true }));
      }),
    /** Waits until the check passes. The screen may need several answers for that. */
    until: (check: () => void) =>
      vi.waitFor(async () => {
        // The check stays outside: act() throws away waiting updates when something fails in it.
        await act(async () => {});
        check();
      }),
    async close() {
      await act(async () => root.unmount());
      stopForgetting();
      element.remove();
    },
  };
}

/** Opens the whole app at an address. */
export async function openApp(address: string) {
  const router = createMemoryRouter(routes, { initialEntries: [address] });
  const page = await show(<RouterProvider router={router} />);
  return { ...page, address: () => router.state.location.pathname, query: () => router.state.location.search, goTo: (path: string) => act(() => router.navigate(path)) };
}
