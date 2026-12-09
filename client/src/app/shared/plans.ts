import { Plan } from '../api/plates-api';

/** The Plans in the order the administrator's select lists them, with their Lithuanian names. */
export const planOptions: readonly { plan: Plan; label: string }[] = [
  { plan: Plan.UpTo5Clients, label: 'Iki 5 klientų' },
  { plan: Plan.UpTo30Clients, label: 'Iki 30 klientų' },
  { plan: Plan.Unlimited, label: 'Neribotas' },
];

export function planLabel(plan: Plan): string {
  return planOptions.find((option) => option.plan === plan)?.label ?? plan;
}
