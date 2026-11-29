import { Component, computed, inject, input } from '@angular/core';
import { PlayerState, flagUrl } from '../../core/models';
import { QuizHubService } from '../../core/quiz-hub.service';
import { Countdown } from '../../shared/countdown';

/** Écran du téléphone pendant l'épreuve des drapeaux. */
@Component({
  selector: 'app-flags-play',
  imports: [Countdown],
  template: `
    @let s = state();
    @let f = s.flags!;

    @if (s.phase === 'FlagsResults') {
      <section class="message">
        @if (f.eliminatedPseudo; as out) {
          @if (out === s.pseudo) {
            <div class="emoji">😵</div>
            <h2>Tu es éliminé·e…</h2>
            <p>Merci d’avoir joué ! Suis la suite sur la TV.</p>
          } @else {
            <div class="emoji">👋</div>
            <h2>{{ out }} est éliminé·e</h2>
            <p>Tu es toujours en jeu !</p>
          }
        } @else if (f.losers.length > 1) {
          <div class="emoji">⚔️</div>
          <h2>Égalité !</h2>
          <p>Départage entre {{ f.losers.join(', ') }}.</p>
        } @else {
          <div class="emoji">🥁</div>
          <h2>Qui est éliminé ?</h2>
          <p>Regarde la TV…</p>
        }
      </section>
    } @else if (!f.participant) {
      <section class="message">
        @if (s.eliminated) {
          <div class="emoji">🍿</div>
          <h2>Tu es éliminé·e</h2>
          <p>Tu peux suivre la suite sur la TV.</p>
        } @else {
          <div class="emoji">👀</div>
          <h2>Manche de départage</h2>
          <p>Tu es qualifié·e, regarde les autres transpirer !</p>
        }
      </section>
    } @else {
      @switch (s.phase) {
        @case ('FlagsIntro') {
          <section class="message">
            <div class="emoji">🏳️</div>
            <h2>Épreuve des drapeaux</h2>
            <p>Un tour de chauffe est possible avant la manche 1, il ne compte pas.</p>
            <p>Des drapeaux vont défiler sur la TV. Retiens-les bien !</p>
          </section>
        }
        @case ('FlagsShowing') {
          <section class="message">
            <div class="emoji big">📺</div>
            <h2>Regarde la TV !</h2>
          </section>
        }
        @default {
          <section class="picking">
            <p class="label">
              {{ f.isWarmup ? 'Tour de chauffe · ne compte pas' : f.isTieBreak ? 'Départage' : 'Manche ' + f.round + ' / ' + f.roundsTotal }}
            </p>
            @if (s.phase === 'FlagsPicking') {
              <app-countdown [timer]="s.timer" />
              <p class="hint">
                Touche les drapeaux que tu as vus :
                <strong>{{ f.myPicks.length }} / {{ f.maxPicks }}</strong>
              </p>
            } @else if (f.myRoundScore !== null) {
              @if (f.isWarmup) {
                <div class="result warmup">
                  {{ f.myRoundScore }} bon{{ f.myRoundScore > 1 ? 's' : '' }} · pour s’échauffer
                </div>
              } @else {
                <div class="result" [class.zero]="f.myRoundScore === 0">
                  +{{ f.myRoundScore }} point{{ f.myRoundScore > 1 ? 's' : '' }}
                </div>
              }
            }
            <div class="grid" [class.ended]="s.phase === 'FlagsRoundEnd'">
              @for (c of f.grid; track c) {
                <button
                  type="button"
                  class="cell"
                  [class.picked]="picked().has(c)"
                  [class.correct]="correct().has(c)"
                  [class.full]="s.phase === 'FlagsPicking' && f.myPicks.length >= f.maxPicks && !picked().has(c)"
                  [disabled]="s.phase !== 'FlagsPicking'"
                  (click)="toggle(c)"
                >
                  <img [src]="url(c)" alt="" />
                  @if (s.phase === 'FlagsRoundEnd' && picked().has(c)) {
                    <span class="mark">{{ correct().has(c) ? '✓' : '✗' }}</span>
                  }
                </button>
              }
            </div>
          </section>
        }
      }
    }
  `,
  styleUrl: './flags-play.scss',
})
export class FlagsPlay {
  private readonly hub = inject(QuizHubService);
  readonly state = input.required<PlayerState>();
  protected readonly url = flagUrl;

  protected readonly picked = computed(() => new Set(this.state().flags?.myPicks ?? []));
  protected readonly correct = computed(() => new Set(this.state().flags?.correct ?? []));

  protected toggle(code: string): void {
    const f = this.state().flags;
    if (!f || this.state().phase !== 'FlagsPicking') return;
    if (!this.picked().has(code) && f.myPicks.length >= f.maxPicks) {
      navigator.vibrate?.([20, 40, 20]);
      return;
    }
    navigator.vibrate?.(15);
    void this.hub.call('ToggleFlag', code);
  }
}
