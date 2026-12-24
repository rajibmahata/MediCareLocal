import { act, type ReactElement } from 'react';
import { createRoot, type Root } from 'react-dom/client';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { Button } from '../shared/components/Button';
import { ConfirmDialog } from '../shared/components/ConfirmDialog';
import { DayStrip } from '../shared/components/DayStrip';
import { HoldTimer } from '../shared/components/HoldTimer';
import { OtpInput } from '../shared/components/OtpInput';
import { QueueRow, type QueueRowData } from '../shared/components/QueueRow';
import { ALL_STATUSES, StatusBadge } from '../shared/components/StatusBadge';
import { TextField } from '../shared/components/TextField';
import { Toast } from '../shared/components/Toast';
import { WeekCalendar } from '../shared/components/WeekCalendar';

vi.stubGlobal('IS_REACT_ACT_ENVIRONMENT', true);

let root: Root;
let page: HTMLElement;
const show = (element: ReactElement) => act(async () => root.render(element));
const buttons = () => [...page.querySelectorAll('button')];
const button = (text: string) => buttons().find((b) => (b.getAttribute('aria-label') ?? b.textContent) === text)!;

beforeEach(() => {
  page = document.body.appendChild(document.createElement('div'));
  root = createRoot(page);
});
afterEach(async () => {
  await act(async () => root.unmount());
  page.remove();
  vi.useRealTimers();
});

describe('shared components', () => {
  it('Button does not work twice while it is busy', async () => {
    const onClick = vi.fn();
    await show(<Button isBusy onClick={onClick}>Save</Button>);
    button('Save').click();
    expect(onClick).not.toHaveBeenCalled();
    expect(button('Save').getAttribute('aria-busy')).toBe('true');
  });

  it('TextField ties its label, hint and error to the input', async () => {
    await show(<TextField label="Name" hint="As on your card" error="Enter a name" value="" onChange={() => {}} />);
    const input = page.querySelector('input')!;
    expect(page.querySelector('label')!.htmlFor).toBe(input.id);
    expect(input.getAttribute('aria-invalid')).toBe('true');
    const about = input.getAttribute('aria-describedby')!.split(' ').map((id) => document.getElementById(id)?.textContent);
    expect(about).toEqual(['As on your card', 'Enter a name']);
  });

  it('OtpInput keeps only six digits of what is pasted', async () => {
    const onChange = vi.fn();
    await show(<OtpInput value="" onChange={onChange} />);
    const input = page.querySelector('input')!;
    await act(async () => {
      Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, 'value')!.set!.call(input, 'Code: 12 34-5678');
      input.dispatchEvent(new Event('input', { bubbles: true }));
    });
    expect(onChange).toHaveBeenCalledWith('123456');
  });

  it('StatusBadge has a word and an icon for every status', async () => {
    for (const status of ALL_STATUSES) {
      await show(<StatusBadge status={status} />);
      expect(page.textContent?.trim()).toBeTruthy();
      expect(page.querySelector('svg')).not.toBeNull();
    }
  });

  it('DayStrip does not offer a full or closed day', async () => {
    const onChoose = vi.fn();
    await show(
      <DayStrip chosen="2026-12-24" onChoose={onChoose} days={[
        { date: '2026-12-24', freeCount: 3 },
        { date: '2026-12-25', freeCount: 4, isClosed: true },
        { date: '2026-12-26', freeCount: 0 },
      ]} />,
    );
    expect(buttons().map((b) => b.disabled)).toEqual([false, true, true]);
    expect(buttons()[0].getAttribute('aria-pressed')).toBe('true');
  });

  it('HoldTimer counts down to the end and says so once', async () => {
    vi.useFakeTimers({ now: 0 });
    const onEnd = vi.fn();
    await show(<HoldTimer endsAt={65_000} onEnd={onEnd} onChooseAgain={() => {}} />);
    expect(page.textContent).toContain('1:05');
    await act(async () => vi.advanceTimersByTime(60_000));
    expect(page.textContent).toContain('0:05');
    expect(onEnd).not.toHaveBeenCalled();
    await act(async () => vi.advanceTimersByTime(20_000));
    expect(onEnd).toHaveBeenCalledTimes(1);
    expect(page.querySelector('[role="alert"]')?.textContent).toContain('no longer held');
  });

  it('QueueRow offers only the steps that fit the status', async () => {
    const steps = async (status: QueueRowData['status']) => {
      await show(<QueueRow visit={{ token: 7, patientName: 'Demo', time: '09:30 AM', status }} onAction={() => {}} />);
      return buttons().map((b) => b.textContent);
    };
    expect(await steps('waiting')).toEqual(['In', 'Did not come']);
    expect(await steps('in_progress')).toEqual(['Out']);
    expect(await steps('done')).toEqual(['Undo']);
    expect(await steps('cancelled')).toEqual([]);
  });

  it('ConfirmDialog asks first and gives the focus back', async () => {
    const [onConfirm, onCancel] = [vi.fn(), vi.fn()];
    const opener = document.body.appendChild(document.createElement('button'));
    opener.focus();
    await show(<ConfirmDialog title="Cancel?" confirmLabel="Yes, cancel it" onConfirm={onConfirm} onCancel={onCancel} />);
    expect(page.querySelector('dialog')?.open).toBe(true);
    await act(async () => button('Cancel').click());
    expect(onCancel).toHaveBeenCalledTimes(1);
    expect(onConfirm).not.toHaveBeenCalled();
    await show(<p />);
    expect(document.activeElement).toBe(opener);
    opener.remove();
  });

  it('Toast closes by itself, but an error stays', async () => {
    vi.useFakeTimers();
    const onClose = vi.fn();
    await show(<Toast tone="bad" text="It failed" onClose={onClose} />);
    await act(async () => vi.advanceTimersByTime(60_000));
    expect(onClose).not.toHaveBeenCalled();
    await show(<Toast text="Saved" onClose={onClose} />);
    await act(async () => vi.advanceTimersByTime(6_000));
    expect(onClose).toHaveBeenCalledTimes(1);
  });

  it('WeekCalendar moves by one week, also over a new year', async () => {
    const onWeekChange = vi.fn();
    await show(<WeekCalendar weekStart="2026-12-28" sessions={[]} onWeekChange={onWeekChange} onOpen={() => {}} />);
    expect(page.querySelectorAll('li')).toHaveLength(7);
    button('Next week').click();
    expect(onWeekChange).toHaveBeenCalledWith('2027-01-04');
  });
});
