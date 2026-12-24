import React, { useEffect, useRef, useState } from 'react';
import { Hourglass } from 'lucide-react';
import { useI18n } from '../i18n/useI18n';
import { Button } from './Button';
import { toneClass } from './styles';

interface HoldTimerProps {
  /** The moment the hold ends, as the server gave it. */
  endsAt: number;
  onEnd?: () => void;
  onChooseAgain: () => void;
}

const secondsLeft = (endsAt: number) => Math.max(0, Math.ceil((endsAt - Date.now()) / 1000));

export const HoldTimer: React.FC<HoldTimerProps> = ({ endsAt, onEnd, onChooseAgain }) => {
  const { t } = useI18n();
  const [left, setLeft] = useState(() => secondsLeft(endsAt));
  const whenEnded = useRef(onEnd);
  useEffect(() => {
    whenEnded.current = onEnd;
  });

  useEffect(() => {
    const update = () => {
      const seconds = secondsLeft(endsAt);
      setLeft(seconds);
      if (seconds === 0) {
        clearInterval(timer);
        whenEnded.current?.();
      }
    };
    const timer = setInterval(update, 1000);
    update();
    return () => clearInterval(timer);
  }, [endsAt]);

  if (left === 0) {
    return (
      <div role="alert" className={`flex flex-wrap items-center justify-between gap-2 rounded-card border p-3 text-base font-bold ${toneClass.waiting}`}>
        <span>{t('ui.hold.ended')}</span>
        <Button variant="secondary" onClick={onChooseAgain}>{t('ui.hold.again')}</Button>
      </div>
    );
  }
  const time = `${Math.floor(left / 60)}:${String(left % 60).padStart(2, '0')}`;
  return (
    // role="timer" is not read out every second.
    <p role="timer" className={`flex items-center gap-2 rounded-card border p-3 text-base font-bold tabular-nums ${toneClass.held}`}>
      <Hourglass className="h-5 w-5 shrink-0" aria-hidden="true" />
      {t('ui.hold.left', { time })}
    </p>
  );
};
