import { Component, DestroyRef, computed, effect, inject, input, signal } from '@angular/core';
import { HostState, flagUrl } from '../../core/models';
import { Countdown } from '../../shared/countdown';

/** Partie centrale de l'écran animateur pendant l'épreuve des drapeaux. */
@Component({
  selector: 'app-flags-host',
  imports: [Countdown],
  template: `
    @let s = state();
    @let f = s.flags!;
    @switch (s.phase) {
      @case ('FlagsIntro') {
        <section class="stage">
          <h1 class="qp-logo title">Drapeaux</h1>
          <ol class="rules">
            <li><strong>{{ f.settings.shownCount }} drapeaux</strong> défilent sur la TV ({{ format(f.settings.flagSeconds) }} s chacun).</li>
            <li>Une grille de <strong>25 drapeaux</strong> apparaît sur vos téléphones : <strong>{{ f.settings.correctCount }}</strong> étaient dans le défilé.</li>
            <li>Jusqu’à <strong>{{ f.settings.maxPicks }} choix</strong>, <strong>{{ f.settings.pickSeconds }} s</strong>. Bon drapeau = 1 point, erreur = 0.</li>
            <li><strong>{{ f.roundsTotal }} manche{{ f.roundsTotal > 1 ? 's' : '' }}</strong>. Classement remis à zéro : <strong>le dernier est éliminé</strong>.</li>
            @if (f.settings.harderFromRound2) {
              <li>Dès la <strong>manche 2</strong>, des <strong>drapeaux jumeaux</strong> se cachent dans la grille. Méfiance !</li>
            }
          </ol>
          <ul class="chips">
            @for (p of f.participants; track p.id) {
              <li>{{ p.pseudo }}</li>
            }
          </ul>
        </section>
      }

      @case ('FlagsShowing') {
        <section class="stage showing">
          @if (slide() < 0) {
            <p class="round-label">{{ roundLabel() }}</p>
            @if (f.isHard) {
              <p class="hard">Mode difficile : attention aux jumeaux !</p>
            }
            <div class="count">{{ -slide() }}</div>
            <p class="muted">Ouvrez grand les yeux…</p>
          } @else if (currentFlag(); as code) {
            @for (c of [code]; track c) {
              <img class="big-flag" [src]="url(c)" alt="" />
            }
            <div class="dots">
              @for (c of f.shown; track c; let i = $index) {
                <i [class.on]="i <= slide()"></i>
              }
            </div>
          } @else {
            <p class="go">À vos téléphones !</p>
          }
        </section>
      }

      @default {
        <section class="stage">
          @if (s.phase === 'FlagsResults') {
            @if (f.eliminatedPseudo; as out) {
              <div class="verdict out">
                <span class="name">{{ out }}</span>
                <span>est éliminé·e</span>
              </div>
            } @else if (f.losers.length === 1) {
              <p class="muted big">Dernière place</p>
              <div class="verdict">
                <span class="name">{{ f.losers[0] }}</span>
              </div>
            } @else {
              <p class="muted big">Égalité à la dernière place !</p>
              <div class="verdict tie">
                <span class="name">{{ f.losers.join(' · ') }}</span>
                <span>Manche de départage</span>
              </div>
            }
          } @else {
            <p class="round-label">{{ roundLabel() }}</p>
            @if (s.phase === 'FlagsPicking') {
              <app-countdown [timer]="s.timer" size="big" />
            } @else {
              <p class="muted">Les {{ f.correct?.length }} drapeaux à retrouver</p>
            }
            <div class="grid" [class.ended]="s.phase === 'FlagsRoundEnd'">
              @for (c of f.grid; track c) {
                <div class="cell" [class.correct]="f.correct?.includes(c)">
                  <img [src]="url(c)" alt="" />
                </div>
              }
            </div>
            @if (s.phase === 'FlagsPicking') {
              <ul class="chips picks">
                @for (p of f.participants; track p.id) {
                  <li [class.full]="p.picks >= f.settings.maxPicks">{{ p.pseudo }} · {{ p.picks }}/{{ f.settings.maxPicks }}</li>
                }
              </ul>
            }
          }
        </section>
      }
    }
  `,
  styleUrl: './flags-host.scss',
})
export class FlagsHost {
  readonly state = input.required<HostState>();
  protected readonly url = flagUrl;

  private readonly now = signal(performance.now());
  private startedAt = 0;

  /** -3, -2, -1 pendant le décompte, puis l'index du drapeau affiché (≥ 10 : défilé terminé). */
  protected readonly slide = computed(() => {
    const f = this.state().flags;
    const elapsed = this.now() - this.startedAt;
    if (!f) return 0;
    if (elapsed < f.countdownMs) return -Math.ceil((f.countdownMs - elapsed) / 1000);
    return Math.floor((elapsed - f.countdownMs) / f.flagMs);
  });

  protected format(n: number): string {
    return Number.isInteger(n) ? String(n) : n.toFixed(1).replace('.', ',');
  }

  protected readonly currentFlag = computed(() => this.state().flags?.shown?.[this.slide()] ?? null);

  protected readonly roundLabel = computed(() => {
    const f = this.state().flags;
    if (!f) return '';
    if (f.isWarmup) return 'Tour de chauffe · ne compte pas';
    if (f.isTieBreak) return 'Manche de départage';
    return `Manche ${f.round} / ${f.roundsTotal}`;
  });

  constructor() {
    // Point de départ du défilé, recalé sur le temps restant envoyé par le serveur.
    effect(() => {
      const t = this.state().timer;
      if (this.state().phase === 'FlagsShowing' && t) {
        this.startedAt = performance.now() - (t.durationMs - t.remainingMs);
      }
    });
    // Préchargement des images du défilé : chaque drapeau ne reste qu'une seconde à l'écran.
    effect(() => {
      for (const code of this.state().flags?.shown ?? []) new Image().src = flagUrl(code);
    });
    const handle = setInterval(() => this.now.set(performance.now()), 50);
    inject(DestroyRef).onDestroy(() => clearInterval(handle));
  }
}
