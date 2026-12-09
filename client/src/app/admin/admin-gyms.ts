import { Component, computed, inject, signal } from '@angular/core';
import { AdminClient, AdminGymResponse, Plan } from '../api/plates-api';
import { PageError, toPageError, UNREACHABLE } from '../api/api-errors';

const planOptions: readonly { plan: Plan; label: string }[] = [
  { plan: Plan.UpTo5Clients, label: 'Iki 5 klientų' },
  { plan: Plan.UpTo30Clients, label: 'Iki 30 klientų' },
  { plan: Plan.Unlimited, label: 'Neribotas' },
];

const NAME_REQUIRED = 'Įveskite sporto salės pavadinimą';

/** By name in Lithuanian order, for the loaded Gyms and a created one alike (the API's order is the database's). */
const byName = (a: AdminGymResponse, b: AdminGymResponse): number => a.name.localeCompare(b.name, 'lt');

/** One line for a failed request: the detail, else the first field message (a 400 without detail), else unreachable. */
function messageOf(pageError: PageError): string {
  return pageError.message ?? Object.values(pageError.fieldErrors ?? {}).flat()[0] ?? UNREACHABLE;
}

/**
 * The platform administrator's start page (`/admin/gyms`): every Gym with its Plan and client count, a Plan select per
 * row (PUT /admin/gyms/{id}/plan, the row then taken from the response), and „Nauja sporto salė“ (POST /admin/gyms),
 * which shows the owner's Invitation link with „Kopijuoti“. The API checks every rule; the page only catches an empty
 * name.
 */
@Component({
  selector: 'app-admin-gyms',
  templateUrl: './admin-gyms.html',
  styleUrl: './admin-gyms.css',
})
export class AdminGyms {
  private readonly admin = inject(AdminClient);

  protected readonly planOptions = planOptions;
  /** As received: the loaded list, then each created Gym appended and each changed row replaced. */
  private readonly gyms = signal<AdminGymResponse[] | null>(null);
  protected readonly sortedGyms = computed(() => this.gyms()?.slice().sort(byName) ?? null);
  protected readonly loadError = signal<string | null>(null);
  /** The Gyms whose Plan change is waiting for the API; their selects are disabled meanwhile. */
  protected readonly savingPlans = signal<ReadonlySet<string>>(new Set());
  protected readonly planError = signal<string | null>(null);

  protected readonly name = signal('');
  protected readonly alsoCoach = signal(false);
  protected readonly submitted = signal(false);
  protected readonly busy = signal(false);
  /** The 400's messages for the name; cleared when the name is edited. */
  protected readonly nameServerErrors = signal<string[]>([]);
  protected readonly createError = signal<string | null>(null);
  protected readonly ownerLink = signal<string | null>(null);
  protected readonly copyState = signal<'idle' | 'copied' | 'failed'>('idle');

  constructor() {
    this.admin.gymsAll().subscribe({
      next: (gyms) => this.gyms.set(gyms),
      error: (error: unknown) => this.loadError.set(toPageError(error).message ?? UNREACHABLE),
    });
  }

  /** „1 iš 5“, or „42, neribota“ when the Plan has no limit (the API sends null). */
  protected clientsText(gym: AdminGymResponse): string {
    return gym.clientLimit == null ? `${gym.clientCount}, neribota` : `${gym.clientCount} iš ${gym.clientLimit}`;
  }

  protected changePlan(gym: AdminGymResponse, event: Event): void {
    const select = event.target as HTMLSelectElement;
    this.planError.set(null);
    this.savingPlans.update((ids) => new Set(ids).add(gym.id));
    this.admin.plan(gym.id, { plan: select.value }).subscribe({
      next: (updated) => {
        this.endSaving(gym.id);
        this.gyms.update((gyms) => gyms?.map((g) => (g.id === updated.id ? updated : g)) ?? null);
      },
      error: (error: unknown) => {
        this.endSaving(gym.id);
        // The row's data is unchanged, so nothing re-renders the select: it is put back by hand.
        select.value = gym.plan;
        this.planError.set(messageOf(toPageError(error)));
      },
    });
  }

  private endSaving(gymId: string): void {
    this.savingPlans.update((ids) => {
      const rest = new Set(ids);
      rest.delete(gymId);
      return rest;
    });
  }

  protected nameErrors(): string[] {
    if (this.submitted() && this.name().trim() === '') {
      return [NAME_REQUIRED];
    }
    return this.nameServerErrors();
  }

  protected onNameInput(event: Event): void {
    this.name.set((event.target as HTMLInputElement).value);
    this.nameServerErrors.set([]);
  }

  protected onAlsoCoachChange(event: Event): void {
    this.alsoCoach.set((event.target as HTMLInputElement).checked);
  }

  protected create(event: Event): void {
    event.preventDefault();
    this.submitted.set(true);
    this.nameServerErrors.set([]);
    this.createError.set(null);
    const name = this.name().trim();
    if (name === '') {
      return;
    }

    this.busy.set(true);
    this.admin.gyms({ name, alsoCoach: this.alsoCoach() }).subscribe({
      next: (created) => {
        this.busy.set(false);
        this.gyms.update((gyms) => (gyms ? [...gyms, created.gym] : gyms));
        this.ownerLink.set(created.ownerInvitation.link);
        this.copyState.set('idle');
        this.name.set('');
        this.alsoCoach.set(false);
        this.submitted.set(false);
      },
      error: (error: unknown) => {
        this.busy.set(false);
        const pageError = toPageError(error);
        const nameMessages = pageError.fieldErrors?.['name'] ?? [];
        this.nameServerErrors.set(nameMessages);
        this.createError.set(nameMessages.length > 0 ? null : messageOf(pageError));
      },
    });
  }

  /** `navigator.clipboard` is missing outside a secure context; that counts as a refusal, the link stays selectable. */
  protected copy(link: string): void {
    Promise.resolve()
      .then(() => navigator.clipboard.writeText(link))
      .then(
        () => this.copyState.set('copied'),
        () => this.copyState.set('failed'),
      );
  }
}
