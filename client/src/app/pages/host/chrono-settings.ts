import { Component, computed, inject, input, output, signal } from '@angular/core';
import { ChronoSettings } from '../../core/models';
import { QuizHubService } from '../../core/quiz-hub.service';

interface Row {
  key: keyof ChronoSettings;
  label: string;
  hint: string;
  step: number;
  min: number;
  max: number;
  unit: string;
}

/** Fenêtre de réglage des règles de la Chronologie (écran animateur). */
@Component({
  selector: 'app-chrono-settings',
  template: `
    <div class="overlay" (click)="closed.emit()">
      <div class="panel qp-card" (click)="$event.stopPropagation()">
        <h2>Règles de la Chronologie</h2>
        <div class="rows">
          @for (row of rows; track row.key) {
            <div class="row">
              <div class="text">
                <span class="label">{{ row.label }}</span>
                <span class="hint">{{ row.hint }}</span>
              </div>
              <div class="stepper">
                <button type="button" (click)="change(row, -1)" [disabled]="draft()[row.key] <= row.min">−</button>
                <span class="value">{{ draft()[row.key] }}{{ row.unit }}</span>
                <button type="button" (click)="change(row, 1)" [disabled]="draft()[row.key] >= row.max">+</button>
              </div>
            </div>
          }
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
export class ChronoSettingsPanel {
  private readonly hub = inject(QuizHubService);
  readonly settings = input.required<ChronoSettings>();
  readonly closed = output<void>();

  private readonly edits = signal<Partial<ChronoSettings>>({});
  protected readonly draft = computed<ChronoSettings>(() => ({ ...this.settings(), ...this.edits() }));
  protected readonly changed = computed(() => Object.keys(this.edits()).length > 0);

  protected readonly rows: Row[] = [
    { key: 'roundSeconds', label: 'Temps par manche', hint: 'Pour remettre les événements dans l’ordre', step: 5, min: 10, max: 120, unit: ' s' },
    { key: 'eventsPerRound', label: 'Événements par manche', hint: 'Nombre d’événements à classer', step: 1, min: 3, max: 6, unit: '' },
    { key: 'rounds', label: 'Nombre de manches', hint: 'Manches avant l’élimination', step: 1, min: 1, max: 20, unit: '' },
  ];

  protected change(row: Row, direction: 1 | -1): void {
    const next = Math.min(row.max, Math.max(row.min, this.draft()[row.key] + direction * row.step));
    this.edits.update((e) => ({ ...e, [row.key]: next }));
  }

  protected apply(): void {
    void this.hub.call('UpdateChronoSettings', this.draft()).then(() => this.closed.emit());
  }
}
