import type { Schemas } from '../../shared/api/client';

const TIMEOUT = 10_000;
const MAX_AGE = 5 * 60_000;

/** Three decimals are about 100 metres. That is enough to find a clinic, and does not point at a home. */
const coarse = (degrees: number) => Math.round(degrees * 1000) / 1000;

/** Asks the device where it is. Fails when the person or the device says no, and outside India. */
export function findMe(): Promise<Schemas['GeoPoint']> {
  return new Promise((resolve, reject) => {
    if (!('geolocation' in navigator)) {
      reject(new Error('No location on this device'));
      return;
    }
    navigator.geolocation.getCurrentPosition(
      ({ coords }) => {
        const place = { lat: coarse(coords.latitude), lng: coarse(coords.longitude) };
        const isInIndia = place.lat >= 6 && place.lat <= 38 && place.lng >= 68 && place.lng <= 98;
        if (isInIndia) resolve(place);
        else reject(new Error('Outside India'));
      },
      () => reject(new Error('Location refused or not found')),
      { timeout: TIMEOUT, maximumAge: MAX_AGE },
    );
  });
}
