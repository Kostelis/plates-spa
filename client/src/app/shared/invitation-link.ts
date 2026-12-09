import { Component, input, linkedSignal } from '@angular/core';

/**
 * An Invitation link to send by hand (no emails in the prototype): the label, the link as selectable text and
 * „Kopijuoti“. `navigator.clipboard` is missing outside a secure context; that counts as a refusal, and the link stays
 * selectable. A new link starts with no copy message.
 */
@Component({
  selector: 'app-invitation-link',
  template: `
    <div class="link-box" role="status">
      <p class="link-label">{{ label() }}</p>
      <code class="link">{{ link() }}</code>
      <div class="copy">
        <button type="button" (click)="copy()">Kopijuoti</button>
        @switch (copyState()) {
          @case ('copied') {
            <span>Nukopijuota</span>
          }
          @case ('failed') {
            <span class="form-error">Nepavyko nukopijuoti. Pažymėkite nuorodą ir nukopijuokite ją.</span>
          }
        }
      </div>
    </div>
  `,
  styles: `
    .link-box {
      margin-top: 1rem;
      padding: 0.75rem 1rem;
      border: 1px solid var(--border);
    }

    .link-label {
      margin: 0 0 0.4rem;
      font-weight: 600;
    }

    .link {
      display: block;
      user-select: all;
      word-break: break-all;
    }

    .copy {
      display: flex;
      align-items: center;
      gap: 0.75rem;
      margin-top: 0.6rem;
    }
  `,
})
export class InvitationLink {
  readonly label = input.required<string>();
  readonly link = input.required<string>();

  protected readonly copyState = linkedSignal<string, 'idle' | 'copied' | 'failed'>({
    source: this.link,
    computation: () => 'idle',
  });

  protected copy(): void {
    const link = this.link();
    Promise.resolve()
      .then(() => navigator.clipboard.writeText(link))
      .then(
        () => this.copyState.set('copied'),
        () => this.copyState.set('failed'),
      );
  }
}
