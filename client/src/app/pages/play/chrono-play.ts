import { CdkDrag, CdkDragDrop, CdkDropList, moveItemInArray } from '@angular/cdk/drag-drop';
import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { ChronoEvent, PlayerState, formatYear } from '../../core/models';
import { QuizHubService } from '../../core/quiz-hub.service';
import { Countdown } from '../../shared/countdown';
import { ChronoCard } from '../../shared/chrono-card';

/** Écran du téléphone pendant la Chronologie : remettre les événements dans l'ordre. */
@Component({
  selector: 'app-chrono-play',
  imports: [Countdown, CdkDropList, CdkDrag, ChronoCard],
  template: `
    @let s = state();
    @let c = s.chrono!;

    @if (s.phase === 'ChronoResults') {
      <section class="message">
        @if (c.eliminatedPseudo; as out) {
          @if (out === s.pseudo) {
            <div class="emoji">😵</div>
            <h2>Tu es éliminé·e…</h2>
            <p>Merci d’avoir joué ! Suis la suite sur la TV.</p>
          } @else {
            <div class="emoji">👋</div>
            <h2>{{ out }} est éliminé·e</h2>
            <p>Tu es toujours en jeu !</p>
          }
        } @else if (c.losers.length > 1) {
          <div class="emoji">⚔️</div>
          <h2>Égalité !</h2>
          <p>Départage entre {{ c.losers.join(', ') }}.</p>
        } @else {
          <div class="emoji">🥁</div>
          <h2>Qui est éliminé ?</h2>
          <p>Regarde la TV…</p>
        }
      </section>
    } @else if (!c.participant) {
      <section class="message">
        <div class="emoji">{{ s.eliminated ? '🍿' : '👀' }}</div>
        <h2>{{ s.eliminated ? 'Tu es éliminé·e' : 'Manche de départage' }}</h2>
        <p>{{ s.eliminated ? 'Tu peux suivre la suite sur la TV.' : 'Tu es qualifié·e, profite du spectacle !' }}</p>
      </section>
    } @else if (s.phase === 'ChronoIntro') {
      <section class="message">
        <div class="emoji">⏳</div>
        <h2>Chronologie</h2>
        <p>Remets les événements dans l’ordre, du plus ancien (à gauche) au plus récent (à droite). Fais glisser les cartes ou utilise les flèches.</p>
      </section>
    } @else if (s.phase === 'ChronoPlaying') {
      <section class="round">
        <p class="label">{{ label() }}</p>
        <app-countdown [timer]="s.timer" />
        <div class="edges"><span>← Plus ancien</span><span>Plus récent →</span></div>
        <div class="row" cdkDropList cdkDropListOrientation="horizontal" (cdkDropListDropped)="drop($event)">
          @for (e of order(); track e.id; let i = $index, first = $first, last = $last) {
            <div class="slot" cdkDrag cdkDragLockAxis="x">
              <span class="pos">{{ i + 1 }}</span>
              <app-chrono-card [event]="e" />
              <div class="arrows">
                <button type="button" (click)="move(i, -1)" [disabled]="first" aria-label="Plus tôt">◀</button>
                <button type="button" (click)="move(i, 1)" [disabled]="last" aria-label="Plus tard">▶</button>
              </div>
            </div>
          }
        </div>
        <p class="hint">Fais glisser les cartes ou utilise les flèches.</p>
        <button type="button" class="qp-btn" [class.green]="!sent()" [class.ghost]="sent()" (click)="send()" [disabled]="sent()">
          {{ sent() ? 'Ordre validé ✓' : c.myOrder ? 'Valider le nouvel ordre' : 'Valider cet ordre' }}
        </button>
        @if (!c.myOrder) {
          <p class="hint">Sans validation, la manche rapporte 0 point.</p>
        }
      </section>
    } @else {
      <section class="round">
        <p class="label">{{ label() }}</p>
        <div class="result" [class.zero]="!c.myGood">
          {{ c.myGood ?? 0 }} / {{ c.events.length }} bien placé{{ (c.myGood ?? 0) > 1 ? 's' : '' }}
          @if (c.isWarmup) {
            <small>pour s’échauffer</small>
          }
        </div>
        <div class="edges"><span>Le bon ordre : ← Plus ancien</span><span>Plus récent →</span></div>
        <div class="row reveal">
          @for (e of correct(); track e.id; let i = $index) {
            <div class="slot" [class.ok]="c.myOrder?.[i] === e.id" [class.ko]="c.myOrder && c.myOrder[i] !== e.id">
              <app-chrono-card [event]="e" />
              <span class="pos">{{ c.myOrder?.[i] === e.id ? '✓' : '✗' }}</span>
            </div>
          }
        </div>
      </section>
    }
  `,
  styleUrl: './chrono-play.scss',
})
export class ChronoPlay {
  private readonly hub = inject(QuizHubService);
  readonly state = input.required<PlayerState>();
  protected readonly year = formatYear;

  /** Ordre en cours de manipulation sur le téléphone. */
  protected readonly order = signal<ChronoEvent[]>([]);
  private roundKey: string | null = null;

  /** L'ordre affiché est celui que le serveur a enregistré. */
  protected readonly sent = computed(() => {
    const mine = this.state().chrono?.myOrder;
    return !!mine && mine.join(',') === this.order().map((e) => e.id).join(',');
  });

  protected readonly correct = computed(() => {
    const c = this.state().chrono;
    if (!c?.correctOrder) return [];
    return c.correctOrder.map((id) => c.events.find((e) => e.id === id)!);
  });

  constructor() {
    // Nouvelle manche : on repart de l'ordre affiché (ou de l'ordre déjà validé après une reconnexion).
    effect(() => {
      const s = this.state();
      const c = s.chrono;
      if (!c || s.phase !== 'ChronoPlaying') return;
      const key = `${c.round}-${c.isWarmup}-${c.isTieBreak}-${c.events.map((e) => e.id + e.label).join('|')}`;
      if (key === this.roundKey) return;
      this.roundKey = key;
      const byId = new Map(c.events.map((e) => [e.id, e]));
      this.order.set(c.myOrder ? c.myOrder.map((id) => byId.get(id)!) : [...c.events]);
    });
  }

  protected label(): string {
    const c = this.state().chrono!;
    if (c.isWarmup) return 'Tour de chauffe · ne compte pas';
    if (c.isTieBreak) return 'Départage';
    return `Manche ${c.round} / ${c.roundsTotal}`;
  }

  protected drop(event: CdkDragDrop<ChronoEvent[]>): void {
    const list = [...this.order()];
    moveItemInArray(list, event.previousIndex, event.currentIndex);
    this.order.set(list);
  }

  protected move(index: number, delta: number): void {
    const list = [...this.order()];
    moveItemInArray(list, index, index + delta);
    this.order.set(list);
    navigator.vibrate?.(10);
  }

  protected send(): void {
    navigator.vibrate?.(25);
    void this.hub.call('SubmitChronoOrder', this.order().map((e) => e.id));
  }
}
