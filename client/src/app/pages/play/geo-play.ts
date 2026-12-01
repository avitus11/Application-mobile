import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { GeoPoint, PlayerState, formatKm } from '../../core/models';
import { QuizHubService } from '../../core/quiz-hub.service';
import { Countdown } from '../../shared/countdown';
import { MapMarker, WorldMap } from '../../shared/world-map';

/** Écran du téléphone pendant l'épreuve Géo : on pose un repère sur la carte. */
@Component({
  selector: 'app-geo-play',
  imports: [Countdown, WorldMap],
  template: `
    @let s = state();
    @let g = s.geo!;

    @if (s.phase === 'GeoResults') {
      <section class="message">
        @if (g.eliminatedPseudo; as out) {
          @if (out === s.pseudo) {
            <div class="emoji">😵</div>
            <h2>Tu es éliminé·e…</h2>
            <p>Merci d’avoir joué ! Suis la suite sur la TV.</p>
          } @else {
            <div class="emoji">👋</div>
            <h2>{{ out }} est éliminé·e</h2>
            <p>Tu es toujours en jeu !</p>
          }
        } @else if (g.losers.length > 1) {
          <div class="emoji">⚔️</div>
          <h2>Égalité !</h2>
          <p>Départage entre {{ g.losers.join(', ') }}.</p>
        } @else {
          <div class="emoji">🥁</div>
          <h2>Qui est éliminé ?</h2>
          <p>Regarde la TV…</p>
        }
      </section>
    } @else if (!g.participant) {
      <section class="message">
        <div class="emoji">{{ s.eliminated ? '🍿' : '👀' }}</div>
        <h2>{{ s.eliminated ? 'Tu es éliminé·e' : 'Manche de départage' }}</h2>
        <p>{{ s.eliminated ? 'Tu peux suivre la suite sur la TV.' : 'Tu es qualifié·e, profite du spectacle !' }}</p>
      </section>
    } @else if (s.phase === 'GeoIntro') {
      <section class="message">
        <div class="emoji">🗺️</div>
        <h2>Où est-ce ?</h2>
        <p>Une ville va s’afficher : place-la sur la carte. Zoome avec deux doigts, touche pour poser ton repère.</p>
      </section>
    } @else {
      <section class="round">
        <p class="label">{{ label() }}</p>
        <h2 class="city">📍 {{ g.cityName }}</h2>
        @if (s.phase === 'GeoPlaying') {
          <app-countdown [timer]="s.timer" />
        }
        <app-world-map
          [interactive]="s.phase === 'GeoPlaying'"
          [markers]="markers()"
          [showLines]="s.phase === 'GeoReveal'"
          [fitKey]="fitKey()"
          (pick)="place($event)"
        />
        @if (s.phase === 'GeoPlaying') {
          <p class="hint">
            @if (myPin()) {
              ✓ Repère posé. Tu peux le déplacer jusqu’à la fin du chrono.
            } @else {
              Zoome avec deux doigts, puis touche la carte pour poser ton repère.
            }
          </p>
        } @else {
          <div class="result" [class.zero]="!g.myPoints">
            @if (g.myDistanceKm !== null) {
              <span>{{ km(g.myDistanceKm) }}</span>
              <strong>{{ g.isWarmup ? g.myPoints + ' pts (pour s’échauffer)' : '+' + g.myPoints + ' pts' }}</strong>
            } @else {
              <strong>Pas de repère posé</strong>
            }
          </div>
        }
      </section>
    }
  `,
  styleUrl: './geo-play.scss',
})
export class GeoPlay {
  private readonly hub = inject(QuizHubService);
  readonly state = input.required<PlayerState>();
  protected readonly km = formatKm;

  /** Repère affiché tout de suite au toucher, sans attendre l'aller-retour serveur. */
  private readonly localPin = signal<GeoPoint | null>(null);
  private roundKey: string | null = null;

  protected readonly myPin = computed(() => this.localPin() ?? this.state().geo?.myGuess ?? null);

  protected readonly markers = computed<MapMarker[]>(() => {
    const g = this.state().geo;
    const pins: MapMarker[] = [];
    const mine = this.myPin();
    if (mine) pins.push({ ...mine, kind: 'me' });
    if (g?.target) pins.push({ ...g.target, kind: 'target', label: g.cityName ?? '' });
    return pins;
  });

  protected readonly fitKey = computed(() => {
    const s = this.state();
    return s.phase === 'GeoReveal' ? `${s.geo?.round}-${s.geo?.cityName}` : null;
  });

  constructor() {
    // Nouvelle manche : on oublie le repère local.
    effect(() => {
      const g = this.state().geo;
      const key = g ? `${g.round}-${g.isWarmup}-${g.isTieBreak}-${g.cityName}` : null;
      if (key !== this.roundKey) {
        this.roundKey = key;
        this.localPin.set(null);
      }
    });
  }

  protected label(): string {
    const g = this.state().geo!;
    if (g.isWarmup) return 'Tour de chauffe · ne compte pas';
    if (g.isTieBreak) return 'Départage';
    return `Manche ${g.round} / ${g.roundsTotal}`;
  }

  protected place(p: GeoPoint): void {
    if (this.state().phase !== 'GeoPlaying') return;
    this.localPin.set(p);
    navigator.vibrate?.(15);
    void this.hub.call('PlaceGeoGuess', p.lat, p.lon);
  }
}
