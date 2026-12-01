import { Component, computed, input } from '@angular/core';
import { HostState, formatYear } from '../../core/models';
import { Countdown } from '../../shared/countdown';
import { ChronoCard } from '../../shared/chrono-card';

/** Partie centrale de l'écran animateur pendant la Chronologie. */
@Component({
  selector: 'app-chrono-host',
  imports: [Countdown, ChronoCard],
  template: `
    @let s = state();
    @let c = s.chrono!;
    @switch (s.phase) {
      @case ('ChronoIntro') {
        <section class="stage">
          <h1 class="qp-logo title">Chronologie</h1>
          <ol class="rules">
            <li><strong>{{ c.settings.eventsPerRound }} événements</strong> historiques s’affichent, sans leur date.</li>
            <li>Sur ton téléphone, range-les de gauche à droite, <strong>du plus ancien au plus récent</strong>, puis valide.</li>
            <li><strong>{{ c.settings.roundSeconds }} s</strong> par manche, <strong>1 point par événement bien placé</strong>.</li>
            <li><strong>{{ c.settings.rounds }} manches</strong>. Classement remis à zéro : <strong>le plus bas score est éliminé</strong>.</li>
          </ol>
          <ul class="chips">
            @for (p of c.players; track p.id) {
              <li>{{ p.pseudo }}</li>
            }
          </ul>
        </section>
      }

      @case ('ChronoResults') {
        <section class="stage">
          @if (c.eliminatedPseudo; as out) {
            <div class="verdict out">
              <span class="name">{{ out }}</span>
              <span>est éliminé·e</span>
            </div>
          } @else if (c.losers.length === 1) {
            <p class="muted big">Plus bas score</p>
            <div class="verdict"><span class="name">{{ c.losers[0].pseudo }}</span></div>
          } @else {
            <p class="muted big">Égalité à la dernière place !</p>
            <div class="verdict tie">
              <span class="name">{{ loserNames() }}</span>
              <span>Manche de départage</span>
            </div>
          }
        </section>
      }

      @default {
        <section class="stage">
          <p class="round-label">{{ label() }}</p>
          @if (s.phase === 'ChronoPlaying') {
            <h2 class="ask">Du plus ancien au plus récent ?</h2>
            <app-countdown [timer]="s.timer" size="big" />
          } @else {
            <h2 class="ask">Le bon ordre</h2>
          }

          <div class="timeline" [class.reveal]="s.phase === 'ChronoReveal'">
            @if (s.phase === 'ChronoReveal') {
              <div class="axis"><span>Plus ancien</span><span>Plus récent</span></div>
            }
            <div class="cards">
              @for (e of c.events; track e.id; let i = $index) {
                <app-chrono-card [event]="e" size="big" [style.animation-delay.ms]="i * 150" />
              }
            </div>
          </div>

          @if (s.phase === 'ChronoPlaying') {
            <ul class="chips placed">
              @for (p of c.players; track p.id) {
                <li [class.done]="p.submitted">{{ p.pseudo }}</li>
              }
            </ul>
          } @else {
            <ul class="chips results">
              @for (p of sortedPlayers(); track p.id) {
                <li [class.perfect]="p.good === c.events.length" [class.zero]="!p.good">
                  {{ p.pseudo }} · {{ p.good ?? 0 }}/{{ c.events.length }}
                </li>
              }
            </ul>
          }
        </section>
      }
    }
  `,
  styleUrl: './chrono-host.scss',
})
export class ChronoHost {
  readonly state = input.required<HostState>();
  protected readonly year = formatYear;

  protected readonly sortedPlayers = computed(() =>
    [...(this.state().chrono?.players ?? [])].sort((a, b) => (b.good ?? 0) - (a.good ?? 0)),
  );

  protected label(): string {
    const c = this.state().chrono!;
    if (c.isWarmup) return 'Tour de chauffe · ne compte pas';
    if (c.isTieBreak) return 'Manche de départage';
    return `Manche ${c.round} / ${c.roundsTotal}`;
  }

  protected loserNames(): string {
    return this.state().chrono!.losers.map((l) => l.pseudo).join(' · ');
  }
}
