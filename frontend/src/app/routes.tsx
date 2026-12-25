import type { RouteObject } from 'react-router';
import { AdminPortal } from '../components/admin/AdminPortal';
import { ClinicPortal } from '../components/clinic/ClinicPortal';
import { DoctorPortal } from '../components/doctor/DoctorPortal';
import { AppFrame } from './AppFrame';
import { PatientOrVisitor, PortalOnly } from './guards';
import {
  AccountPage,
  BookingPage,
  BookingsPage,
  BrokenPage,
  ClinicPage,
  DoctorPage,
  HomePage,
  NotFoundPage,
  PasswordPage,
  PrivacyPage,
  SearchPage,
} from './pages';
import { paths } from './paths';

const forPatients = (page: React.ReactNode) => <PatientOrVisitor>{page}</PatientOrVisitor>;

export const routes: RouteObject[] = [
  ...(__DEMO__
    ? [{ path: '/components', lazy: async () => ({ Component: (await import('../demo/ComponentsPage')).ComponentsPage }) }]
    : []),
  {
    element: <AppFrame />,
    children: [
      {
        errorElement: <BrokenPage />,
        children: [
          { path: paths.home, element: forPatients(<HomePage />) },
          { path: paths.search, element: forPatients(<SearchPage />) },
          { path: '/clinics/:clinicSlug', element: forPatients(<ClinicPage />) },
          { path: '/clinics/:clinicSlug/doctors/:doctorSlug', element: forPatients(<DoctorPage />) },
          { path: '/clinics/:clinicSlug/doctors/:doctorSlug/book/:slotId', element: forPatients(<BookingPage />) },
          { path: paths.bookings, element: forPatients(<BookingsPage />) },
          { path: paths.account, element: forPatients(<AccountPage />) },
          { path: paths.privacy, element: <PrivacyPage /> },
          { path: paths.clinicPortal, element: <PortalOnly portal="clinic"><ClinicPortal /></PortalOnly> },
          { path: paths.doctorPortal, element: <PortalOnly portal="doctor"><DoctorPortal /></PortalOnly> },
          { path: paths.adminPortal, element: <PortalOnly portal="admin"><AdminPortal /></PortalOnly> },
          { path: paths.setPassword, element: <PasswordPage /> },
          { path: '*', element: <NotFoundPage /> },
        ],
      },
    ],
  },
];
