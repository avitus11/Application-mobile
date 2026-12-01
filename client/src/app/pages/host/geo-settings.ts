import { Component, computed, inject, input, output, signal } from '@angular/core';
import { GeoSettings } from '../../core/models';
import { QuizHubService } from '../../core/quiz-hub.service';

/** Fenêtre de réglage des règles de l'épreuve Géo (écran animateur). */
@Component({
  selector: 'app-geo-settings',
  template: `
    <div class="overlay" (click)="closed.emit()">
      <div class="panel qp-card" (click)="$event.stopPropagation()">
        <h2>Règles de « Où est-ce ? »</h2>
        <div class="rows">
          <div class="row">
            <div class="text">
              <span class="label">Temps par manche</span>
              <span class="hint">Pour placer la ville sur la carte</span>
            </div>
            <div class="stepper">
              <button type="button" (click)="change('roundSeconds', -5, 10, 120)" [disabled]="draft().roundSeconds <= 10">−</button>
              <span class="value">{{ draft().roundSeconds }} s</span>
              <button type="button" (click)="change('roundSeconds', 5, 10, 120)" [disabled]="draft().roundSeconds >= 120">+</button>
            </div>
          </div>
          <div class="row">
            <div class="text">
              <span class="label">Nombre de manches</span>
              <span class="hint">Manches avant l’élimination</span>
            </div>
            <div class="stepper">
              <button type="button" (click)="change('rounds', -1, 1, 20)" [disabled]="draft().rounds <= 1">−</button>
              <span class="value">{{ draft().rounds }}</span>
              <button type="button" (click)="change('rounds', 1, 1, 20)" [disabled]="draft().rounds >= 20">+</button>
            </div>
          </div>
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
export class GeoSettingsPanel {
  private readonly hub = inject(QuizHubService);
  readonly settings = input.required<GeoSettings>();
  readonly closed = output<void>();

  private readonly edits = signal<Partial<GeoSettings>>({});
  protected readonly draft = computed<GeoSettings>(() => ({ ...this.settings(), ...this.edits() }));
  protected readonly changed = computed(() => Object.keys(this.edits()).length > 0);

  protected change(key: keyof GeoSettings, delta: number, min: number, max: number): void {
    const next = Math.min(max, Math.max(min, this.draft()[key] + delta));
    this.edits.update((e) => ({ ...e, [key]: next }));
  }

  protected apply(): void {
    void this.hub.call('UpdateGeoSettings', this.draft()).then(() => this.closed.emit());
  }
}
