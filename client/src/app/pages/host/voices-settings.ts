import { Component, computed, inject, input, output, signal } from '@angular/core';
import { VoicesSettings } from '../../core/models';
import { QuizHubService } from '../../core/quiz-hub.service';

/** Fenêtre de réglage des règles de l'épreuve Voix (écran animateur). */
@Component({
  selector: 'app-voices-settings',
  template: `
    <div class="overlay" (click)="closed.emit()">
      <div class="panel qp-card" (click)="$event.stopPropagation()">
        <h2>Règles de « Qui parle ? »</h2>
        <div class="rows">
          <div class="row">
            <div class="text">
              <span class="label">Temps pour répondre</span>
              <span class="hint">Durée du chrono après chaque extrait</span>
            </div>
            <div class="stepper">
              <button type="button" (click)="step(-5)" [disabled]="draft().answerSeconds <= 5">−</button>
              <span class="value">{{ draft().answerSeconds }} s</span>
              <button type="button" (click)="step(5)" [disabled]="draft().answerSeconds >= 120">+</button>
            </div>
          </div>
          <label class="row toggle">
            <div class="text">
              <span class="label">Chrono après l’extrait</span>
              <span class="hint">Décoché : le chrono démarre dès le début de l’extrait</span>
            </div>
            <input type="checkbox" [checked]="draft().timerAfterExtract" (change)="toggleTimer()" />
          </label>
        </div>
        <div class="actions">
          <span class="spacer"></span>
          <button type="button" class="qp-btn ghost" (click)="closed.emit()">Annuler</button>
          <button type="button" class="qp-btn green" (click)="apply()" [disabled]="!changed()">Appliquer</button>
        </div>
      </div>
    </div>
  `,
  styleUrl: './flags-settings.scss',
})
export class VoicesSettingsPanel {
  private readonly hub = inject(QuizHubService);
  readonly settings = input.required<VoicesSettings>();
  readonly closed = output<void>();

  private readonly edits = signal<Partial<VoicesSettings>>({});
  protected readonly draft = computed<VoicesSettings>(() => ({ ...this.settings(), ...this.edits() }));
  protected readonly changed = computed(() => Object.keys(this.edits()).length > 0);

  protected step(delta: number): void {
    const next = Math.min(120, Math.max(5, this.draft().answerSeconds + delta));
    this.edits.update((e) => ({ ...e, answerSeconds: next }));
  }

  protected toggleTimer(): void {
    this.edits.update((e) => ({ ...e, timerAfterExtract: !this.draft().timerAfterExtract }));
  }

  protected apply(): void {
    void this.hub.call('UpdateVoicesSettings', this.draft()).then(() => this.closed.emit());
  }
}
