import React, { useRef, useState } from 'react';
import { Stethoscope, Ticket, UserRound, type LucideIcon } from 'lucide-react';
import { nativeFeedback } from '../../services/nativeFeedback';
import { Button } from '../../shared/components/Button';
import { card, focusRing } from '../../shared/components/styles';
import { localText } from '../../shared/i18n/localText';
import { useI18n } from '../../shared/i18n/useI18n';
import { Loaded } from '../../shared/query/Loaded';
import { useCategories } from './hooks';
import { SearchForm } from './SearchForm';
import type { Search } from './searchAddress';
import { SpecialtyHelper } from './SpecialtyHelper';

const DEMO_PLACES = [
  { pin: '560034', city: 'patient.home.cityBengaluru' },
  { pin: '110016', city: 'patient.home.cityDelhi' },
  { pin: '700029', city: 'patient.home.cityKolkata' },
  { pin: '400050', city: 'patient.home.cityMumbai' },
  { pin: '600018', city: 'patient.home.cityChennai' },
] as const;

const Shortcut: React.FC<{ icon: LucideIcon; title: string; about: string; onOpen: () => void }> = ({ icon: Icon, title, about, onOpen }) => (
  <button type="button" onClick={onOpen} className={`${card} flex min-w-0 items-center gap-3 text-left hover:border-primary ${focusRing}`}>
    <Icon className="h-6 w-6 shrink-0 text-primary" aria-hidden="true" />
    <span className="min-w-0">
      <span className="block text-base font-bold break-words">{title}</span>
      <span className="block text-sm break-words text-on-surface-variant">{about}</span>
    </span>
  </button>
);

interface HomeScreenProps {
  onSearch: (search: Search) => void;
  onOpenMyBookings: () => void;
  onOpenAccount: () => void;
}

/** P1: where to search, and for which kind of doctor. */
export const HomeScreen: React.FC<HomeScreenProps> = ({ onSearch, onOpenMyBookings, onOpenAccount }) => {
  const { t, language } = useI18n();
  const categories = useCategories();
  const [categoryId, setCategoryId] = useState<string>();
  const chosen = categories.data?.find((category) => category.id === categoryId);
  const searchCard = useRef<HTMLDivElement>(null);

  // The search needs a place, so choosing a specialty leads to the search box.
  const choose = (id: string) => {
    nativeFeedback.tap();
    setCategoryId(id);
    searchCard.current?.querySelector('input')?.focus();
  };
  const searchAt = (place: Search['place']) => onSearch({ place, filters: { categoryId } });

  return (
    <div className="space-y-4">
      <div ref={searchCard} className={`${card} space-y-3`}>
        <p role="status" className={chosen ? 'flex flex-wrap items-center gap-x-3 text-base' : 'sr-only'}>
          {chosen && <span>{t('patient.home.lookingFor', { specialty: localText(chosen.name, language) })}</span>}
        </p>
        {chosen && <Button variant="quiet" className="-mt-3 px-0" onClick={() => setCategoryId(undefined)}>{t('patient.home.anySpecialty')}</Button>}
        <SearchForm place={null} onSearch={searchAt} />
        {__DEMO__ && (
          <div className="flex flex-wrap items-center gap-2 text-sm">
            <span className="font-semibold">{t('patient.home.quickPin')}</span>
            {DEMO_PLACES.map(({ pin, city }) => (
              <button key={pin} type="button" onClick={() => searchAt({ text: pin })} className={`min-h-12 rounded-control border border-outline px-3 hover:bg-surface-container-low ${focusRing}`}>
                {t('patient.home.cityPin', { city: t(city), pin })}
              </button>
            ))}
          </div>
        )}
      </div>

      <section aria-labelledby="specialties" className="space-y-3">
        <h2 id="specialties" className="text-lg font-bold">{t('patient.home.chooseSpecialty')}</h2>
        <Loaded query={categories}>
          {(all) => (
            <div className="grid grid-cols-[repeat(auto-fill,minmax(8.5rem,1fr))] gap-2">
              {all.filter((category) => category.parentId === null).map((category) => (
                <button
                  key={category.id}
                  type="button"
                  aria-pressed={category.id === categoryId}
                  onClick={() => choose(category.id)}
                  className={`flex min-h-14 min-w-0 items-center gap-2 rounded-control border px-3 py-2 text-left text-base font-semibold ${
                    category.id === categoryId ? 'border-primary bg-primary text-on-primary' : 'border-outline-variant bg-clinical-white hover:border-primary'
                  } ${focusRing}`}
                >
                  <Stethoscope className="h-5 w-5 shrink-0" aria-hidden="true" />
                  <span className="min-w-0 break-words hyphens-auto">{localText(category.name, language)}</span>
                </button>
              ))}
            </div>
          )}
        </Loaded>
      </section>

      {categories.data && <SpecialtyHelper categories={categories.data} onChoose={choose} />}

      <div className="grid gap-2 sm:grid-cols-2">
        <Shortcut icon={Ticket} title={t('app.menu.myBookings')} about={t('patient.home.bookingsAbout')} onOpen={onOpenMyBookings} />
        <Shortcut icon={UserRound} title={t('app.menu.myAccount')} about={t('patient.account.about')} onOpen={onOpenAccount} />
      </div>
    </div>
  );
};
