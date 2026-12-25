import React, { useState } from 'react';
import { SlidersHorizontal } from 'lucide-react';
import { useI18n } from '../i18n/useI18n';
import { Button } from './Button';
import { Sheet } from './Sheet';

interface FilterSheetProps {
  /** How many filters are on now. */
  activeCount: number;
  /** The sheet opens. The fields must show the filters that are on now. */
  onOpen?: () => void;
  onApply: () => void;
  onReset: () => void;
  /** The filter fields. */
  children: React.ReactNode;
}

export const FilterSheet: React.FC<FilterSheetProps> = ({ activeCount, onOpen, onApply, onReset, children }) => {
  const { t, format } = useI18n();
  const [isOpen, setIsOpen] = useState(false);
  return (
    <>
      <Button
        variant="secondary"
        aria-haspopup="dialog"
        onClick={() => {
          onOpen?.();
          setIsOpen(true);
        }}
        icon={<SlidersHorizontal className="h-5 w-5 shrink-0" aria-hidden="true" />}
      >
        {activeCount > 0 ? t('ui.filter.openCount', { count: format.number(activeCount) }) : t('ui.filter.open')}
      </Button>
      {isOpen && (
        <Sheet
          title={t('ui.filter.open')}
          onClose={() => setIsOpen(false)}
          footer={
            <>
              <Button variant="quiet" onClick={onReset}>{t('ui.filter.reset')}</Button>
              <Button
                onClick={() => {
                  onApply();
                  setIsOpen(false);
                }}
              >
                {t('ui.filter.apply')}
              </Button>
            </>
          }
        >
          {children}
        </Sheet>
      )}
    </>
  );
};
