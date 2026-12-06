// GET /me answers mirroring the section 7 demo data (src/Plates.Api/Demo), plus the roles the demo has no user for.
import { MeResponse } from '../app/api/plates-api';

const gym = { id: '0b5c3a52-1d1e-4c43-9d0e-6a3c2a9e0a01', name: 'Plates demonstracinis klubas' };

export const clientMe: MeResponse = {
  userId: '0b5c3a52-1d1e-4c43-9d0e-6a3c2a9e0a02',
  displayName: 'Mantas Klientas',
  roles: ['client'],
  gym,
  coach: { id: '0b5c3a52-1d1e-4c43-9d0e-6a3c2a9e0a03', displayName: 'Rūta Trenerė' },
};

/** The demo coach is also the Gym's owner; the API lists roles in order. */
export const coachOwnerMe: MeResponse = {
  userId: '0b5c3a52-1d1e-4c43-9d0e-6a3c2a9e0a03',
  displayName: 'Rūta Trenerė',
  roles: ['coach', 'owner'],
  gym,
  coach: undefined,
};

export const coachMe: MeResponse = {
  userId: '0b5c3a52-1d1e-4c43-9d0e-6a3c2a9e0a04',
  displayName: 'Tomas Treneris',
  roles: ['coach'],
  gym,
  coach: undefined,
};

export const ownerMe: MeResponse = {
  userId: '0b5c3a52-1d1e-4c43-9d0e-6a3c2a9e0a05',
  displayName: 'Ona Savininkė',
  roles: ['owner'],
  gym,
  coach: undefined,
};

/** A platform administrator belongs to no Gym. */
export const platformAdminMe: MeResponse = {
  userId: '0b5c3a52-1d1e-4c43-9d0e-6a3c2a9e0a06',
  displayName: 'Platformos administratorius',
  roles: ['platform-admin'],
  gym: undefined,
  coach: undefined,
};
