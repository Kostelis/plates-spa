/** The Lithuanian name of an API role, as a table shows it („Klientas“); an unknown role is shown as sent. */
const roleNames: Record<string, string> = { client: 'Klientas', coach: 'Treneris', owner: 'Savininkas' };

export function roleName(role: string): string {
  return roleNames[role] ?? role;
}
