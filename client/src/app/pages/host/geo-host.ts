import { Component, computed, input } from '@angular/core';
import { HostState, formatKm } from '../../core/models';
import { Countdown } from '../../shared/countdown';
import { MapMarker, WorldMap } from '../../shared/world-map';

/** Partie centrale de l'écran animateur pendant l'épreuve Géo. */
@Component({
  selector: 'app-geo-host',
  imports: [Countdown, WorldMap],
  template: `
    @let s = state();
    @let g = s.geo!;
    @switch (s.phase) {
      @case ('GeoIntro') {
        <section class="stage">
          <h1 class="qp-logo title">Où est-ce ?</h1>
          <ol class="rules">
            <li>Le nom d’une <strong>ville</strong> s’affiche.</li>
            <li>Place-la sur la carte de ton téléphone : <strong>zoome avec deux doigts</strong>, touche pour poser ton repère.</li>
            <li><strong>{{ g.settings.roundSeconds }} s</strong> par manche. Pile dessus = <strong>1000 points</strong>, plus tu t’éloignes, moins tu marques.</li>
            <li><strong>{{ g.settings.rounds }} manches</strong>. Classement remis à zéro : <strong>le plus bas score est éliminé</strong>.</li>
          </ol>
          <ul class="chips">
            @for (p of g.players; track p.id) {
              <li>{{ p.pseudo }}</li>
            }
          </ul>
        </section>
      }

      @case ('GeoResults') {
        <section class="stage">
          @if (g.eliminatedPseudo; as out) {
            <div class="verdict out">
              <span class="name">{{ out }}</span>
              <span>est éliminé·e</span>
            </div>
          } @else if (g.losers.length === 1) {
            <p class="muted big">Plus bas score</p>
            <div class="verdict"><span class="name">{{ g.losers[0].pseudo }}</span></div>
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
        <section class="round">
          <header class="city-bar">
            <span class="label">{{ label() }}</span>
            <h1 class="city">📍 {{ g.cityName }}</h1>
            @if (s.phase === 'GeoPlaying') {
              <app-countdown [timer]="s.timer" size="big" />
            }
          </header>
          <div class="body" [class.reveal]="s.phase === 'GeoReveal'">
            <app-world-map [markers]="markers()" [showLines]="true" [fitKey]="fitKey()" />
            @if (s.phase === 'GeoReveal') {
              <ol class="distances">
                @for (p of sortedResults(); track p.id; let i = $index) {
                  <li [style.animation-delay.ms]="i * 80">
                    <span class="who">{{ p.pseudo }}</span>
                    <span class="km">{{ km(p.distanceKm) }}</span>
                    <span class="pts">+{{ p.points ?? 0 }}</span>
                  </li>
                }
              </ol>
            } @else {
              <ul class="chips placed">
                @for (p of g.players; track p.id) {
                  <li [class.done]="p.placed">{{ p.pseudo }}</li>
                }
              </ul>
            }
          </div>
        </section>
      }
    }
  `,
  styleUrl: './geo-host.scss',
})
export class GeoHost {
  readonly state = input.required<HostState>();
  protected readonly km = formatKm;

  protected readonly markers = computed<MapMarker[]>(() => {
    const g = this.state().geo;
    if (!g || this.state().phase !== 'GeoReveal') return [];
    const pins: MapMarker[] = g.players
      .filter((p) => p.guess)
      .map((p) => ({ lat: p.guess!.lat, lon: p.guess!.lon, kind: 'other', label: p.pseudo }));
    if (g.target) pins.push({ ...g.target, kind: 'target', label: g.cityName ?? '' });
    return pins;
  });

  /** À la révélation, la carte se recentre sur la ville et les repères. */
  protected readonly fitKey = computed(() => {
    const s = this.state();
    return s.phase === 'GeoReveal' ? `${s.geo?.round}-${s.geo?.cityName}` : null;
  });

  protected readonly sortedResults = computed(() =>
    [...(this.state().geo?.players ?? [])].sort((a, b) => (b.points ?? 0) - (a.points ?? 0)),
  );

  protected label(): string {
    const g = this.state().geo!;
    if (g.isWarmup) return 'Tour de chauffe · ne compte pas';
    if (g.isTieBreak) return 'Manche de départage';
    return `Manche ${g.round} / ${g.roundsTotal}`;
  }

  protected loserNames(): string {
    return this.state().geo!.losers.map((l) => l.pseudo).join(' · ');
  }
}
