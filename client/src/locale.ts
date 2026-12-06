// The app's one locale: Lithuanian (decimal comma, Lithuanian dates). Registered once, on import.
import { registerLocaleData } from '@angular/common';
import localeLt from '@angular/common/locales/lt';

registerLocaleData(localeLt);

export const APP_LOCALE = 'lt';
