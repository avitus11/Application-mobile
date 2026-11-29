import { Component, ElementRef, effect, inject, input, signal, viewChild } from '@angular/core';
import { HostState } from '../../core/models';
import { QuizHubService } from '../../core/quiz-hub.service';
import { Countdown } from '../../shared/countdown';

/** Partie centrale de l'écran animateur pendant l'épreuve Voix. */
@Component({
  selector: 'app-voices-host',
  imports: [Countdown],
  template: `
    @let s = state();
    @let v = s.voices!;

    <!-- Le lecteur reste en place pendant l'écoute et la correction (pour réécouter). -->
    <audio #player (ended)="onEnded()" (playing)="playing.set(true)" (pause)="playing.set(false)" preload="auto"></audio>

    @switch (s.phase) {
      @case ('VoicesIntro') {
        <section class="stage">
          <h1 class="qp-logo title">Qui parle ?</h1>
          <ol class="rules">
            <li>Un <strong>extrait</strong> passe sur la TV : une personnalité parle.</li>
            <li>Tape son nom sur ton téléphone. Pas de propositions : <strong>si tu sais, tu sais</strong> !</li>
            <li><strong>{{ v.settings.answerSeconds }} s</strong> pour répondre{{ v.settings.timerAfterExtract ? ' après la fin de l’extrait' : '' }}. Les fautes de frappe sont tolérées.</li>
            <li><strong>{{ v.roundsTotal }} extrait{{ v.roundsTotal > 1 ? 's' : '' }}</strong>. Classement remis à zéro : <strong>le dernier est éliminé</strong>.</li>
          </ol>
          <ul class="chips">
            @for (a of v.answers; track a.playerId) {
              <li>{{ a.pseudo }}</li>
            }
          </ul>
        </section>
      }

      @case ('VoicesPlaying') {
        <section class="stage playing">
          <p class="round-label">{{ label() }}</p>
          <div class="mic" [class.on]="playing()">
            <span class="emoji">🎙️</span>
            <div class="bars">
              @for (b of bars; track $index) {
                <i [style.animation-delay.ms]="$index * 90"></i>
              }
            </div>
          </div>
          <h2 class="ask">Qui parle ?</h2>
          @if (v.timerStarted) {
            <app-countdown [timer]="s.timer" size="big" />
          } @else {
            <p class="muted">Le chrono démarre à la fin de l’extrait.</p>
          }
          <button type="button" class="qp-btn ghost" (click)="replay()">↻ Réécouter</button>
          <ul class="chips answered">
            @for (a of v.answers; track a.playerId) {
              <li [class.done]="a.answered">{{ a.pseudo }}</li>
            }
          </ul>
        </section>
      }

      @case ('VoicesReview') {
        <section class="stage">
          <p class="round-label">{{ label() }}</p>
          <p class="muted">C’était…</p>
          <h1 class="reveal">{{ v.correctAnswer }}</h1>
          <div class="answers">
            @for (a of v.answers; track a.playerId) {
              <button type="button" class="answer" [class.ok]="a.validated" [class.ko]="!a.validated" (click)="toggle(a.playerId)">
                <span class="mark">{{ a.validated ? '✓' : '✗' }}</span>
                <span class="who">{{ a.pseudo }}</span>
                <span class="text">{{ a.text ?? '(pas de réponse)' }}</span>
              </button>
            }
          </div>
          <p class="muted small">Une réponse mal corrigée ? Clique dessus pour la valider ou la refuser.</p>
          <button type="button" class="qp-btn ghost" (click)="replay()">↻ Réécouter</button>
        </section>
      }

      @case ('VoicesResults') {
        <section class="stage">
          @if (v.eliminatedPseudo; as out) {
            <div class="verdict out">
              <span class="name">{{ out }}</span>
              <span>est éliminé·e</span>
            </div>
          } @else if (v.losers.length === 1) {
            <p class="muted big">Dernière place</p>
            <div class="verdict"><span class="name">{{ v.losers[0].pseudo }}</span></div>
          } @else {
            <p class="muted big">Égalité à la dernière place !</p>
            <div class="verdict tie">
              <span class="name">{{ loserNames() }}</span>
              <span>{{ v.hasTiebreakExtract ? 'Extrait de départage' : 'À l’animateur de trancher' }}</span>
            </div>
          }
        </section>
      }
    }
  `,
  styleUrl: './voices-host.scss',
})
export class VoicesHost {
  private readonly hub = inject(QuizHubService);
  readonly state = input.required<HostState>();
  private readonly player = viewChild<ElementRef<HTMLAudioElement>>('player');
  protected readonly playing = signal(false);
  protected readonly bars = Array.from({ length: 9 });
  private lastUrl: string | null = null;

  constructor() {
    // Nouvel extrait : lecture automatique sur la TV.
    effect(() => {
      const s = this.state();
      const url = s.voices?.audioUrl ?? null;
      const audio = this.player()?.nativeElement;
      if (!audio || !url || url === this.lastUrl) return;
      this.lastUrl = url;
      // La source est posée ici (et pas par liaison de modèle) pour être sûr de lire le nouvel extrait.
      audio.src = url;
      if (s.phase === 'VoicesPlaying') {
        audio.play().catch(() => this.playing.set(false));
      }
    });
  }

  protected label(): string {
    const v = this.state().voices!;
    if (v.isWarmup) return 'Tour de chauffe · ne compte pas';
    if (v.isTieBreak) return 'Extrait de départage';
    return `Extrait ${v.round} / ${v.roundsTotal}`;
  }

  protected loserNames(): string {
    return this.state().voices!.losers.map((l) => l.pseudo).join(' · ');
  }

  protected onEnded(): void {
    this.playing.set(false);
    if (this.state().phase === 'VoicesPlaying') void this.hub.call('VoicesExtractEnded');
  }

  protected replay(): void {
    const audio = this.player()?.nativeElement;
    if (!audio?.src) return;
    audio.currentTime = 0;
    void audio.play();
  }

  protected toggle(playerId: string): void {
    void this.hub.call('ToggleVoiceAnswer', playerId);
  }
}
