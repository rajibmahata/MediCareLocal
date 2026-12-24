import React, { useEffect, useState } from 'react';
import { FlaskConical } from 'lucide-react';
import { DEMO_CODE } from '../../demo/demoCode';
import { authService } from '../../services/authService';
import { OfflineDiagnosticsModal } from '../pwa/OfflineDiagnosticsModal';
import { QaTestRunnerModal } from '../qa/QaTestRunnerModal';
import { useI18n } from '../../shared/i18n/useI18n';

const VISITOR = 'visitor';
const buttonClass =
  'min-h-12 rounded-xl border border-amber-900 bg-white px-3 font-bold text-amber-950 hover:bg-amber-100 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-amber-950';

/** Marks the demo build on every screen and holds its tools. The normal build does not contain it. */
export const DemoBar: React.FC = () => {
  const { t } = useI18n();
  const [currentId, setCurrentId] = useState<string>(VISITOR);
  const [openTool, setOpenTool] = useState<'tests' | 'storage' | null>(null);

  useEffect(() => authService.subscribe((user) => setCurrentId(user?.id ?? VISITOR)), []);

  return (
    <aside aria-label={t('demo.bar.title')} className="border-b-2 border-amber-900 bg-amber-200 p-3 text-sm text-amber-950">
      <p className="flex items-start gap-2">
        <FlaskConical className="mt-0.5 h-5 w-5 shrink-0" aria-hidden="true" />
        <span>
          <strong>{t('demo.bar.title')}</strong> {t('demo.bar.notice')} {t('demo.bar.code')} <strong className="font-mono">{DEMO_CODE}</strong>
        </span>
      </p>
      <details className="mt-1">
        <summary className="flex min-h-12 cursor-pointer items-center font-bold underline focus-visible:outline-2 focus-visible:outline-amber-950">
          {t('demo.bar.tools')}
        </summary>
        <div className="flex flex-wrap items-end gap-2">
          <label className="min-w-0 flex-1 basis-48 font-bold">
            {t('demo.bar.viewAs')}
            <select
              value={currentId}
              onChange={(e) => authService.viewAsDemoPerson(e.target.value === VISITOR ? null : e.target.value)}
              className="mt-1 block min-h-12 w-full rounded-xl border border-amber-900 bg-white px-2 text-base font-normal focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-amber-950"
            >
              <option value={VISITOR}>{t('demo.bar.visitor')}</option>
              {authService.getAllUsers().map((user) => (
                <option key={user.id} value={user.id}>{user.name}</option>
              ))}
            </select>
          </label>
          <button type="button" className={buttonClass} onClick={() => setOpenTool('tests')}>{t('demo.bar.tests')}</button>
          <button type="button" className={buttonClass} onClick={() => setOpenTool('storage')}>{t('demo.bar.storage')}</button>
          <a href="/components" className={`${buttonClass} inline-flex items-center`}>{t('demo.bar.components')}</a>
        </div>
      </details>

      <QaTestRunnerModal isOpen={openTool === 'tests'} onClose={() => setOpenTool(null)} />
      {openTool === 'storage' && (
        <div role="dialog" aria-modal="true" aria-label={t('demo.bar.storage')} className="fixed inset-0 z-50 overflow-y-auto bg-white p-4">
          <OfflineDiagnosticsModal onClose={() => setOpenTool(null)} />
        </div>
      )}
    </aside>
  );
};
