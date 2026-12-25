import React, { useEffect, useRef, useState } from 'react';
import { Crosshair, MapPin } from 'lucide-react';
import { Button } from '../../shared/components/Button';
import { SearchBox } from '../../shared/components/SearchBox';
import { focusRing } from '../../shared/components/styles';
import { useI18n } from '../../shared/i18n/useI18n';
import { useAreaSuggestions, useMyPlace } from './hooks';
import { readPlace, type Search } from './searchAddress';

interface SearchFormProps {
  /** What the results on the screen are for. */
  place: Search['place'];
  onSearch: (place: NonNullable<Search['place']>) => void;
}

/** Where to search: a PIN code, the name of an area, or the place of the person. */
export const SearchForm: React.FC<SearchFormProps> = ({ place, onSearch }) => {
  const { t, format } = useI18n();
  const searched = place && place !== 'here' ? place.text : '';
  const [shown, setShown] = useState(searched);
  const [typed, setTyped] = useState(searched);
  const [isTyping, setIsTyping] = useState(false);
  const [problem, setProblem] = useState<string | null>(null);
  const [isLocationMissing, setIsLocationMissing] = useState(false);
  const myPlace = useMyPlace();
  const { data: areas = [] } = useAreaSuggestions(isTyping ? typed : '');
  if (shown !== searched) {
    // The place changed somewhere else, such as with the back button.
    setShown(searched);
    setTyped(searched);
    setIsTyping(false);
  }

  // Finding the person can take long. What they do in the meantime is newer, so it wins.
  const waiting = useRef<symbol | null>(null);
  useEffect(() => () => { waiting.current = null; }, [searched]);
  const newestSearch = useRef(onSearch);
  useEffect(() => { newestSearch.current = onSearch; });

  const isSuggesting = isTyping && areas.length > 0;

  const search = (text: string) => {
    waiting.current = null;
    const found = readPlace(text);
    if (typeof found === 'string') {
      setProblem(found === 'wrongPin' ? t('common.validation.pinInvalid') : t('patient.home.searchEmpty'));
      return;
    }
    setTyped(found.text);
    setIsTyping(false);
    setProblem(null);
    setIsLocationMissing(false);
    onSearch({ text: found.text });
  };

  const searchHere = async () => {
    setIsLocationMissing(false);
    setProblem(null);
    const turn = Symbol();
    waiting.current = turn;
    const { isSuccess } = await myPlace.refetch();
    if (waiting.current !== turn) return;
    setIsLocationMissing(!isSuccess);
    if (!isSuccess) return;
    setTyped('');
    setIsTyping(false);
    newestSearch.current('here');
  };

  return (
    <div className="space-y-3">
      <SearchBox
        label={t('patient.home.searchLabel')}
        placeholder={t('patient.home.searchPlaceholder')}
        value={typed}
        error={problem}
        onChange={(text) => {
          waiting.current = null;
          setTyped(text);
          setIsTyping(true);
          setProblem(null);
        }}
        onSearch={() => search(typed)}
      />
      <p role="status" className="sr-only">{isSuggesting && t('patient.home.places', { count: format.number(areas.length) })}</p>
      {isSuggesting && (
        <ul aria-label={t('patient.home.choosePlace')} className="divide-y divide-outline-variant rounded-control border border-outline-variant">
          {areas.map((area) => (
            <li key={`${area.pinCode} ${area.area}`}>
              <button
                type="button"
                onClick={() => search(area.pinCode)}
                className={`flex min-h-12 w-full items-center gap-2 px-3 py-2 text-left text-base hover:bg-surface-container-low ${focusRing}`}
              >
                <MapPin className="h-4 w-4 shrink-0 text-primary" aria-hidden="true" />
                <span className="min-w-0 break-words">{t('patient.search.area', { area: area.area, district: area.district, pin: area.pinCode })}</span>
              </button>
            </li>
          ))}
        </ul>
      )}
      <Button
        variant="secondary"
        isBusy={myPlace.isFetching}
        onClick={() => void searchHere()}
        icon={<Crosshair className="h-5 w-5 shrink-0" aria-hidden="true" />}
      >
        {myPlace.isFetching ? t('patient.home.locating') : t('patient.home.detectLocation')}
      </Button>
      {isLocationMissing && <p role="alert" className="text-base font-semibold text-status-error-text">{t('patient.home.locationFailed')}</p>}
    </div>
  );
};
