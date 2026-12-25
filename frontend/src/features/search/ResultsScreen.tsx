import React from 'react';
import { MapPin, SearchX } from 'lucide-react';
import { Button } from '../../shared/components/Button';
import { ClinicCard } from '../../shared/components/ClinicCard';
import { EmptyState } from '../../shared/components/ScreenState';
import { card } from '../../shared/components/styles';
import { hasCode } from '../../shared/api/errors';
import { useI18n } from '../../shared/i18n/useI18n';
import { errorText } from '../../shared/query/errorText';
import { Loaded } from '../../shared/query/Loaded';
import type { Area, ClinicPage } from './data';
import { useClinicSearch } from './hooks';
import { SearchFilters } from './SearchFilters';
import { SearchForm } from './SearchForm';
import { countFilters, readPlace, type Search } from './searchAddress';

interface ResultsScreenProps {
  search: Search;
  onSearch: (search: Search) => void;
  onOpenClinic: (slug: string) => void;
}

/** P2: the clinics around a place, nearest first. */
export const ResultsScreen: React.FC<ResultsScreenProps> = ({ search, onSearch, onOpenClinic }) => {
  const { t, format } = useI18n();
  const { hasPlace, query } = useClinicSearch(search);
  const clearFilters = () => onSearch({ ...search, filters: {} });
  const pages = query.data?.pages ?? [];
  const areaName = (area: Area) => t('patient.search.area', { area: area.area, district: area.district, pin: area.pinCode });

  const asked = search.place && search.place !== 'here' ? readPlace(search.place.text) : null;
  const kind = asked && typeof asked !== 'string' ? asked.kind : null;

  const title = () => {
    if (search.place === null || search.place === 'here') return t('patient.search.nearYou');
    const { text } = search.place;
    const matched = pages[0]?.matchedArea;
    if (matched) return t('patient.search.near', { place: areaName(matched) });
    return kind === 'pinCode' ? t('patient.search.forPin', { pin: text }) : t('patient.search.near', { place: text });
  };

  const nothingFound = (first: ClinicPage) => {
    if (kind === 'area' && !first.matchedArea) {
      return <EmptyState title={t('patient.search.unknownPlace')} text={t('patient.search.unknownPlaceHelp')} />;
    }
    if (first.nearestAreas.length > 0) {
      return (
        <section className={`${card} space-y-3`} aria-labelledby="nearest">
          <h3 id="nearest" className="flex items-center gap-2 text-lg font-bold">
            <SearchX className="h-6 w-6 shrink-0 text-on-surface-variant" aria-hidden="true" />
            {t('patient.search.noneHere')}
          </h3>
          <p>{t('patient.search.nearestAreas')}</p>
          <ul className="space-y-2">
            {first.nearestAreas.map((area) => (
              <li key={`${area.pinCode} ${area.area}`}>
                <NearestArea area={area} name={areaName(area)} onChoose={() => onSearch({ ...search, place: { text: area.pinCode } })} />
              </li>
            ))}
          </ul>
        </section>
      );
    }
    if (countFilters(search.filters) > 0) {
      return (
        <EmptyState
          title={t('patient.search.noneFit')}
          text={t('patient.search.noneFitHelp')}
          action={{ label: t('ui.filter.reset'), onPress: clearFilters }}
        />
      );
    }
    return <EmptyState title={t('patient.search.noneHere')} text={t('patient.search.noneHereHelp')} />;
  };

  const results = () => {
    if (!hasPlace) return <EmptyState icon={MapPin} title={t('patient.search.noPlace')} text={t('patient.search.noPlaceHelp')} />;
    // An old or changed link can hold a filter that the API does not know.
    if (hasCode(query.error, 'VALIDATION_FAILED')) {
      return (
        <EmptyState
          title={t('patient.search.badSearch')}
          text={t('patient.search.badSearchHelp')}
          action={{ label: t('ui.filter.reset'), onPress: clearFilters }}
        />
      );
    }
    return (
      <Loaded query={query}>
        {() => {
          const clinics = pages.flatMap((page) => page.items);
          return (
            <>
              <p role="status" className="sr-only">{t('patient.home.clinicCount', { count: format.number(clinics.length) })}</p>
              {clinics.length === 0 && !query.hasNextPage && nothingFound(pages[0])}
              {/* With filters, the API looks at the clinics in parts, and a part can hold none that fits. */}
              {clinics.length === 0 && query.hasNextPage && <EmptyState title={t('patient.search.noneNear')} text={t('patient.search.noneNearHelp')} />}
              <ul className="space-y-3">
                {clinics.map((clinic) => (
                  <li key={clinic.id}><ClinicCard clinic={clinic} onOpen={() => onOpenClinic(clinic.slug)} /></li>
                ))}
              </ul>
              {query.isFetchNextPageError && <p role="alert" className="font-semibold text-status-error-text">{errorText(t, query.error)}</p>}
              {query.hasNextPage && (
                <Button variant="secondary" className="w-full" isBusy={query.isFetchingNextPage} onClick={() => void query.fetchNextPage()}>
                  {t('patient.search.more')}
                </Button>
              )}
            </>
          );
        }}
      </Loaded>
    );
  };

  return (
    <div className="space-y-4">
      <div className={card}>
        <SearchForm place={search.place} onSearch={(place) => onSearch({ ...search, place })} />
      </div>
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h2 className="min-w-0 text-heading font-bold break-words">{hasPlace ? title() : t('patient.search.title')}</h2>
        <SearchFilters filters={search.filters} onChange={(filters) => onSearch({ ...search, filters })} />
      </div>
      {pages[0]?.matchedArea && <p className="text-base text-on-surface-variant">{t('patient.search.otherPlace')}</p>}
      <div className="space-y-3">{results()}</div>
    </div>
  );
};

const NearestArea: React.FC<{ area: Area; name: string; onChoose: () => void }> = ({ area, name, onChoose }) => {
  const { t, format } = useI18n();
  return (
    <Button variant="secondary" className="w-full justify-between text-left" onClick={onChoose}>
      <span className="min-w-0 break-words">{name}</span>
      {area.distanceKm !== undefined && (
        <span className="shrink-0 font-normal">{t('ui.clinic.distance', { km: format.number(area.distanceKm, { maximumFractionDigits: 1 }) })}</span>
      )}
    </Button>
  );
};
