import React, { useSyncExternalStore } from 'react';
import { Toast } from '../components/Toast';
import { getNotice, showNotice, subscribeToNotice } from './notices';

/** The place on the screen for showNotice. Used once, in the frame of the app. */
export const NoticeHost: React.FC = () => {
  const notice = useSyncExternalStore(subscribeToNotice, getNotice);
  if (!notice) return null;
  return (
    <div className="fixed inset-x-0 bottom-20 z-50 flex justify-center px-3">
      <Toast text={notice.text} tone={notice.tone} onClose={() => showNotice(null)} />
    </div>
  );
};
