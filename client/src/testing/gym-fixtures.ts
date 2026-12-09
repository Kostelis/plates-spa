// The owner's API answers (GET /gym, GET /coaches, GET /invitations, POST /invitations), on the section 7 demo Gym.
import { CoachResponse, GymUsageResponse, InvitationLinkResponse, InvitationResponse, Plan } from '../app/api/plates-api';
import { coachMe, coachOwnerMe, ownerMe } from './fixtures';

export const GYM_URL = '/api/gym';
export const COACHES_URL = '/api/coaches';
export const INVITATIONS_URL = '/api/invitations';
export const invitationUrl = (id: string): string => `/api/invitations/${id}`;

/** The demo Gym: one client (Mantas Klientas) and one pending client Invitation on the 5-client Plan. */
export const demoUsage: GymUsageResponse = {
  id: '0b5c3a52-1d1e-4c43-9d0e-6a3c2a9e0a01',
  name: 'Plates demonstracinis klubas',
  plan: Plan.UpTo5Clients,
  clientLimit: 5,
  clientUsers: 1,
  pendingClientInvitations: 1,
  clientCount: 2,
};

/** The API sends `null` for an unlimited Plan's limit. */
export const unlimitedUsage = {
  ...demoUsage,
  plan: Plan.Unlimited,
  clientLimit: null,
  clientUsers: 30,
  pendingClientInvitations: 2,
  clientCount: 32,
} as unknown as GymUsageResponse;

export const ruta: CoachResponse = { id: coachOwnerMe.userId, displayName: coachOwnerMe.displayName };
export const tomas: CoachResponse = { id: coachMe.userId, displayName: coachMe.displayName };

/** GET /coaches, in Lithuanian order as the API orders it. */
export const demoCoaches: CoachResponse[] = [ruta, tomas];

const ona = { id: ownerMe.userId, displayName: ownerMe.displayName };

/** A client Invitation the owner sent for Tomas Treneris. */
export const clientInvitation: InvitationResponse = {
  id: 'a1b2c3d4-0000-4000-8000-000000000001',
  roles: ['client'],
  invitedBy: ona,
  coach: tomas,
  createdAt: '2026-12-09T10:00:00+00:00',
  expiresAt: '2026-12-16T12:00:00+00:00',
};

/** A coach Invitation the demo coach-owner sent. */
export const coachInvitation = {
  id: 'a1b2c3d4-0000-4000-8000-000000000002',
  roles: ['coach'],
  invitedBy: ruta,
  coach: null,
  createdAt: '2026-12-08T10:00:00+00:00',
  expiresAt: '2026-12-15T12:00:00+00:00',
} as unknown as InvitationResponse;

/** The administrator's owner Invitation: the API sends `null` for the inviter (the administrator has no Gym). */
export const adminInvitation = {
  id: 'a1b2c3d4-0000-4000-8000-000000000003',
  roles: ['owner'],
  invitedBy: null,
  coach: null,
  createdAt: '2026-12-07T10:00:00+00:00',
  expiresAt: '2026-12-14T12:00:00+00:00',
} as unknown as InvitationResponse;

/** GET /invitations, newest first as the API orders it. */
export const pendingInvitations: InvitationResponse[] = [clientInvitation, coachInvitation, adminInvitation];

export const coachLink: InvitationLinkResponse = {
  id: 'a1b2c3d4-0000-4000-8000-000000000011',
  roles: ['coach'],
  expiresAt: '2026-12-16T12:00:00+00:00',
  link: 'http://localhost/invite/coach-token-1',
};

export const clientLink: InvitationLinkResponse = {
  id: 'a1b2c3d4-0000-4000-8000-000000000012',
  roles: ['client'],
  expiresAt: '2026-12-16T12:00:00+00:00',
  link: 'http://localhost/invite/client-token-1',
};

/** The API's limit text (src/Plates.Api/Invitations/InviterEndpoints.cs, ClientLimitReached). */
export const LIMIT_REACHED = 'Pasiekta plano klientų riba (5). Norėdami pakviesti daugiau klientų, pakeiskite planą.';
export const limitProblem = { title: 'Bad Request', status: 400, detail: LIMIT_REACHED };

export const CHOOSE_COACH = 'Pasirinkite trenerį';
export const chooseCoachProblem = { title: 'Bad Request', status: 400, errors: { coachId: [CHOOSE_COACH] } };
