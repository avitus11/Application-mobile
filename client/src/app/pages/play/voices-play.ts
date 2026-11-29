import { Component, effect, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { PlayerState } from '../../core/models';
import { QuizHubService } from '../../core/quiz-hub.service';
import { Countdown } from '../../shared/countdown';

/** Écran du téléphone pendant l'épreuve Voix : réponse tapée librement. */
@Component({
  selector: 'app-voices-play',
  imports: [FormsModule, Countdown],
  template: `
    @let s = state();
    @let v = s.voices!;

    @if (s.phase === 'VoicesResults') {
      <section class="message">
        @if (v.eliminatedPseudo; as out) {
          @if (out === s.pseudo) {
            <div class="emoji">😵</div>
            <h2>Tu es éliminé·e…</h2>
            <p>Merci d’avoir joué ! Suis la suite sur la TV.</p>
          } @else {
            <div class="emoji">👋</div>
            <h2>{{ out }} est éliminé·e</h2>
            <p>Tu es toujours en jeu !</p>
          }
        } @else if (v.losers.length > 1) {
          <div class="emoji">⚔️</div>
          <h2>Égalité !</h2>
          <p>Entre {{ v.losers.join(', ') }}.</p>
        } @else {
          <div class="emoji">🥁</div>
          <h2>Qui est éliminé ?</h2>
          <p>Regarde la TV…</p>
        }
      </section>
    } @else if (!v.participant) {
      <section class="message">
        <div class="emoji">{{ s.eliminated ? '🍿' : '👀' }}</div>
        <h2>{{ s.eliminated ? 'Tu es éliminé·e' : 'Extrait de départage' }}</h2>
        <p>{{ s.eliminated ? 'Tu peux suivre la suite sur la TV.' : 'Tu es qualifié·e, profite du spectacle !' }}</p>
      </section>
    } @else {
      @switch (s.phase) {
        @case ('VoicesIntro') {
          <section class="message">
            <div class="emoji">🎙️</div>
            <h2>Qui parle ?</h2>
            <p>Écoute l’extrait sur la TV et tape le nom de la personnalité.</p>
          </section>
        }
        @case ('VoicesPlaying') {
          <section class="answering">
            <p class="label">{{ label() }}</p>
            @if (v.timerStarted) {
              <app-countdown [timer]="s.timer" />
            } @else {
              <p class="hint">🎧 Écoute bien…</p>
            }
            <form (ngSubmit)="send()">
              <input
                class="qp-input"
                name="answer"
                [(ngModel)]="draft"
                maxlength="40"
                autocomplete="off"
                autocapitalize="words"
                placeholder="Nom de la personnalité"
              />
              <button class="qp-btn pink" type="submit" [disabled]="!draft.trim() || draft.trim() === v.myAnswer">
                {{ v.myAnswer ? 'Modifier' : 'Envoyer' }}
              </button>
            </form>
            @if (v.myAnswer; as mine) {
              <p class="sent">Réponse envoyée : <strong>{{ mine }}</strong></p>
              <p class="hint">Tu peux la modifier jusqu’à la fin du chrono.</p>
            }
          </section>
        }
        @case ('VoicesReview') {
          <section class="message">
            <p class="label">{{ label() }}</p>
            <p>C’était…</p>
            <h2 class="reveal">{{ v.correctAnswer }}</h2>
            <div class="result" [class.ok]="v.myValidated" [class.ko]="!v.myValidated">
              @if (v.myValidated) {
                ✓ {{ v.isWarmup ? 'Bien vu (pour s’échauffer)' : 'Bien joué, +1 point' }}
              } @else {
                ✗ {{ v.myAnswer ? 'Raté' : 'Pas de réponse' }}
              }
            </div>
            @if (v.myAnswer; as mine) {
              <p>Ta réponse : {{ mine }}</p>
            }
          </section>
        }
      }
    }
  `,
  styleUrl: './voices-play.scss',
})
export class VoicesPlay {
  private readonly hub = inject(QuizHubService);
  readonly state = input.required<PlayerState>();
  protected draft = '';
  private readonly lastRound = signal<string | null>(null);

  constructor() {
    // Nouvel extrait : le champ est vidé.
    effect(() => {
      const v = this.state().voices;
      const key = v ? `${v.round}-${v.isWarmup}-${v.isTieBreak}` : null;
      if (this.state().phase === 'VoicesPlaying' && key !== this.lastRound()) {
        this.lastRound.set(key);
        this.draft = v?.myAnswer ?? '';
      }
    });
  }

  protected label(): string {
    const v = this.state().voices!;
    if (v.isWarmup) return 'Tour de chauffe · ne compte pas';
    if (v.isTieBreak) return 'Départage';
    return `Extrait ${v.round} / ${v.roundsTotal}`;
  }

  protected send(): void {
    const text = this.draft.trim();
    if (!text) return;
    navigator.vibrate?.(20);
    void this.hub.call('SubmitVoiceAnswer', text);
  }
}
