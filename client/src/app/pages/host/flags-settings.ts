import { Component, computed, inject, input, output, signal } from '@angular/core';
import { FlagsSettings } from '../../core/models';
import { QuizHubService } from '../../core/quiz-hub.service';

interface Row {
  key: Exclude<keyof FlagsSettings, 'lookalikes' | 'harderFromRound2'>;
  label: string;
  hint: string;
  step: number;
  min: number;
  max: (s: FlagsSettings) => number;
  unit: string;
}

/** Fenêtre de réglage des règles de l'épreuve des drapeaux (écran animateur). */
@Component({
  selector: 'app-flags-settings',
  template: `
    <div class="overlay" (click)="closed.emit()">
      <div class="panel qp-card" (click)="$event.stopPropagation()">
        <h2>Règles des drapeaux</h2>

        <div class="rows">
          @for (row of rows; track row.key) {
            <div class="row">
              <div class="text">
                <span class="label">{{ row.label }}</span>
                <span class="hint">{{ row.hint }}</span>
              </div>
              <div class="stepper">
                <button type="button" (click)="change(row, -1)" [disabled]="draft()[row.key] <= row.min">−</button>
                <span class="value">{{ format(draft()[row.key]) }}{{ row.unit }}</span>
                <button type="button" (click)="change(row, 1)" [disabled]="draft()[row.key] >= row.max(draft())">+</button>
              </div>
            </div>
          }
          <label class="row toggle">
            <div class="text">
              <span class="label">Pièges qui se ressemblent</span>
              <span class="hint">La grille contient en priorité des sosies des drapeaux montrés</span>
            </div>
            <input type="checkbox" [checked]="draft().lookalikes" (change)="toggleLookalikes()" />
          </label>
        </div>

          <label class="row toggle">
            <div class="text">
              <span class="label">Plus dur dès la manche 2</span>
              <span class="hint">Des drapeaux quasi identiques (jumeaux) sont cachés ensemble dans la grille</span>
            </div>
            <input type="checkbox" [checked]="draft().harderFromRound2" (change)="toggleHarder()" />
          </label>

        <p class="summary">
          Défilé de {{ format(draft().shownCount * draft().flagSeconds) }} s · grille de 25 dont
          {{ draft().correctCount }} bons · {{ draft().maxPicks }} choix · {{ draft().pickSeconds }} s
        </p>

        <div class="actions">
          <button type="button" class="qp-btn ghost" (click)="reset()">Valeurs par défaut</button>
          <span class="spacer"></span>
          <button type="button" class="qp-btn ghost" (click)="closed.emit()">Annuler</button>
          <button type="button" class="qp-btn green" (click)="apply()" [disabled]="!changed()">Appliquer</button>
        </div>
      </div>
    </div>
  `,
  styleUrl: './flags-settings.scss',
})
export class FlagsSettingsPanel {
  private readonly hub = inject(QuizHubService);
  readonly settings = input.required<FlagsSettings>();
  readonly closed = output<void>();

  private readonly edits = signal<Partial<FlagsSettings>>({});
  protected readonly draft = computed<FlagsSettings>(() => ({ ...this.settings(), ...this.edits() }));
  protected readonly changed = computed(() => Object.keys(this.edits()).length > 0);

  protected readonly rows: Row[] = [
    { key: 'flagSeconds', label: 'Temps par drapeau', hint: 'Durée d’affichage de chaque drapeau', step: 0.5, min: 0.5, max: () => 5, unit: ' s' },
    { key: 'shownCount', label: 'Drapeaux qui défilent', hint: 'Nombre de drapeaux montrés par manche', step: 1, min: 3, max: () => 20, unit: '' },
    { key: 'correctCount', label: 'Bons drapeaux dans la grille', hint: 'Combien de drapeaux du défilé sont à retrouver', step: 1, min: 1, max: (s) => s.shownCount, unit: '' },
    { key: 'maxPicks', label: 'Choix max par joueur', hint: 'Nombre de cases qu’un joueur peut cocher', step: 1, min: 1, max: () => 10, unit: '' },
    { key: 'pickSeconds', label: 'Temps pour choisir', hint: 'Durée d’ouverture de la grille', step: 10, min: 10, max: () => 180, unit: ' s' },
    { key: 'rounds', label: 'Nombre de manches', hint: 'Manches avant l’élimination', step: 1, min: 1, max: () => 5, unit: '' },
  ];

  protected change(row: Row, direction: 1 | -1): void {
    const current = this.draft();
    const next = Math.min(row.max(current), Math.max(row.min, current[row.key] + direction * row.step));
    const patch: Partial<FlagsSettings> = { ...this.edits(), [row.key]: next };
    // Moins de drapeaux montrés que de bons drapeaux : on ajuste pour rester cohérent.
    if (row.key === 'shownCount' && current.correctCount > next) patch.correctCount = next;
    this.edits.set(patch);
  }

  protected toggleLookalikes(): void {
    this.edits.update((e) => ({ ...e, lookalikes: !this.draft().lookalikes }));
  }

  protected toggleHarder(): void {
    this.edits.update((e) => ({ ...e, harderFromRound2: !this.draft().harderFromRound2 }));
  }

  protected format(n: number): string {
    return Number.isInteger(n) ? String(n) : n.toFixed(1).replace('.', ',');
  }

  protected apply(): void {
    void this.hub.call('UpdateFlagsSettings', this.draft()).then(() => this.closed.emit());
  }

  protected reset(): void {
    void this.hub.call('ResetFlagsSettings').then(() => this.closed.emit());
  }
}
