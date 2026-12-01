import { Component, input } from '@angular/core';
import { ChronoEvent, formatYear } from '../core/models';

/** Carte d'un événement : illustration (image ou emoji) et légende juste en dessous. */
@Component({
  selector: 'app-chrono-card',
  template: `
    @let e = event();
    <div class="card" [class.big]="size() === 'big'" [class.row]="size() === 'row'">
      @if (e.year !== null) {
        <span class="year">{{ year(e.year) }}</span>
      }
      <div class="picture">
        @if (e.imageUrl) {
          <img [src]="e.imageUrl" alt="" draggable="false" />
        } @else {
          <span class="emoji">{{ e.emoji ?? '📜' }}</span>
        }
      </div>
      <p class="caption">{{ e.label }}</p>
    </div>
  `,
  styles: `
    :host { display: block; min-width: 0; }
    .card {
      position: relative; height: 100%; display: flex; flex-direction: column; overflow: hidden;
      border-radius: 0.9rem; background: var(--qp-white); color: var(--qp-ink);
      box-shadow: 0 4px 0 rgb(0 0 0 / 0.3);
    }
    .picture {
      display: grid; place-items: center; aspect-ratio: 4 / 3;
      background: linear-gradient(160deg, #efe4ff, #d9ecff);
    }
    .picture img { width: 100%; height: 100%; object-fit: cover; display: block; pointer-events: none; }
    .emoji { font-size: 2.3rem; line-height: 1; }
    .caption {
      margin: 0; padding: 0.4rem 0.35rem 0.5rem; flex: 1;
      font-size: 0.72rem; font-weight: 800; line-height: 1.2; text-align: center;
      hyphens: auto; overflow-wrap: anywhere;
    }
    .year {
      position: absolute; top: 0.3rem; left: 50%; translate: -50% 0; z-index: 1;
      padding: 0.1rem 0.45rem; border-radius: 999px; white-space: nowrap;
      background: var(--qp-yellow); color: var(--qp-ink); font-size: 0.75rem; font-weight: 900;
      box-shadow: 0 2px 6px rgb(0 0 0 / 0.3);
    }
    .big { border-radius: 1.25rem; box-shadow: 0 7px 0 rgb(0 0 0 / 0.3); }
    .big .emoji { font-size: clamp(4rem, 7vw, 6.5rem); }
    .big .caption { padding: 0.8rem 0.9rem 1rem; font-size: clamp(1.1rem, 1.7vw, 1.6rem); line-height: 1.2; }
    .big .year { top: 0.6rem; padding: 0.2rem 1rem; font-size: clamp(1.3rem, 2vw, 2rem); }
    /* Téléphone : vignette à gauche, légende à droite, une ligne par événement */
    .row { flex-direction: row; align-items: center; min-height: 4.2rem; }
    .row .picture { flex: none; width: 5rem; height: 100%; min-height: 4.2rem; aspect-ratio: auto; }
    .row .emoji { font-size: 2rem; }
    .row .caption { padding: 0.5rem 0.6rem; font-size: 0.95rem; text-align: left; overflow-wrap: normal; }
    .row .year { position: static; translate: none; order: 3; margin-right: 0.5rem; font-size: 0.85rem; box-shadow: none; }
  `,
})
export class ChronoCard {
  readonly event = input.required<ChronoEvent>();
  readonly size = input<'small' | 'big' | 'row'>('small');
  protected readonly year = formatYear;
}
