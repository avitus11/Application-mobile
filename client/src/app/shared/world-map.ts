import { Component, ElementRef, afterNextRender, computed, effect, input, output, signal, viewChild } from '@angular/core';
import { geoNaturalEarth1, geoPath } from 'd3-geo';
import { select } from 'd3-selection';
import 'd3-transition';
import { ZoomBehavior, ZoomTransform, zoom, zoomIdentity } from 'd3-zoom';
import { feature, mesh } from 'topojson-client';
import type { GeometryCollection, Topology } from 'topojson-specification';

export interface MapMarker {
  lat: number;
  lon: number;
  kind: 'target' | 'me' | 'other';
  label?: string;
}

const WIDTH = 960;
const HEIGHT = 500;

/** Carte chargée une seule fois (fichier local : fonctionne sans internet). */
let mapData: Promise<{ land: string; borders: string; sphere: string }> | null = null;

const projection = geoNaturalEarth1().fitExtent(
  [
    [4, 4],
    [WIDTH - 4, HEIGHT - 4],
  ],
  { type: 'Sphere' },
);
const path = geoPath(projection);

function loadMap() {
  mapData ??= fetch('map/countries-50m.json')
    .then((r) => r.json() as Promise<Topology<{ countries: GeometryCollection }>>)
    .then((topo) => ({
      land: path(feature(topo, topo.objects.countries)) ?? '',
      borders: path(mesh(topo, topo.objects.countries, (a, b) => a !== b)) ?? '',
      sphere: path({ type: 'Sphere' }) ?? '',
    }));
  return mapData;
}

/**
 * Carte du monde zoomable (pincer / molette, glisser pour se déplacer), sans noms de pays.
 * En mode interactif, un toucher pose un repère et renvoie sa latitude / longitude.
 */
@Component({
  selector: 'app-world-map',
  template: `
    <div class="wrap">
      <svg #svg [attr.viewBox]="'0 0 ' + width + ' ' + height" [class.interactive]="interactive()">
        <g [attr.transform]="transformAttr()">
          <path class="sea" [attr.d]="shapes()?.sphere" />
          <path class="land" [attr.d]="shapes()?.land" />
          <path class="borders" [attr.d]="shapes()?.borders" />
        </g>
        <g>
          @for (l of lines(); track $index) {
            <line [attr.x1]="l.x1" [attr.y1]="l.y1" [attr.x2]="l.x2" [attr.y2]="l.y2" class="link" />
          }
          @for (m of placed(); track $index) {
            <g [attr.transform]="'translate(' + m.x + ',' + m.y + ') scale(' + markerScale() + ')'" class="marker {{ m.kind }}">
              @if (m.kind === 'target') {
                <circle r="11" class="halo" />
                <path d="M0,-9 L2.6,-3 9,-2.8 4.2,1.6 5.6,8 0,4.6 -5.6,8 -4.2,1.6 -9,-2.8 -2.6,-3Z" />
              } @else {
                <path d="M0,0 C-6,-9 -8,-12 -8,-16 A8,8 0 1 1 8,-16 C8,-12 6,-9 0,0Z" />
                <circle cy="-16" r="3" class="dot" />
              }
              @if (m.label) {
                <text [attr.y]="m.kind === 'target' ? 24 : -28" text-anchor="middle">{{ m.label }}</text>
              }
            </g>
          }
        </g>
      </svg>
      <div class="zoom-buttons">
        <button type="button" (click)="zoomBy(2)" aria-label="Zoomer">+</button>
        <button type="button" (click)="zoomBy(0.5)" aria-label="Dézoomer">−</button>
        <button type="button" (click)="reset()" aria-label="Vue du monde">⟲</button>
      </div>
    </div>
  `,
  styleUrl: './world-map.scss',
})
export class WorldMap {
  readonly interactive = input(false);
  readonly markers = input<MapMarker[]>([]);
  /** Trace un trait entre chaque repère et la cible. */
  readonly showLines = input(false);
  /** Quand cette valeur change, la vue se recentre sur les repères (révélation). */
  readonly fitKey = input<string | null>(null);
  readonly pick = output<{ lat: number; lon: number }>();

  protected readonly width = WIDTH;
  protected readonly height = HEIGHT;
  private readonly svg = viewChild.required<ElementRef<SVGSVGElement>>('svg');
  protected readonly shapes = signal<{ land: string; borders: string; sphere: string } | null>(null);
  private readonly transform = signal<ZoomTransform>(zoomIdentity);
  private zoomBehavior?: ZoomBehavior<SVGSVGElement, unknown>;
  private lastFit: string | null = null;
  /** Les repères gardent une taille lisible, que la carte fasse 380 px (téléphone) ou 1600 px (TV). */
  protected readonly markerScale = signal(1);

  protected readonly transformAttr = computed(() => this.transform().toString());

  protected readonly placed = computed(() => {
    const t = this.transform();
    return this.markers()
      .map((m) => {
        const p = projection([m.lon, m.lat]);
        if (!p) return null;
        const [x, y] = t.apply(p);
        return { ...m, x, y };
      })
      .filter((m) => m !== null)
      // La cible est dessinée en dernier, par-dessus les repères.
      .sort((a, b) => (a.kind === 'target' ? 1 : 0) - (b.kind === 'target' ? 1 : 0));
  });

  protected readonly lines = computed(() => {
    if (!this.showLines()) return [];
    const placed = this.placed();
    const target = placed.find((m) => m.kind === 'target');
    if (!target) return [];
    return placed.filter((m) => m.kind !== 'target').map((m) => ({ x1: m.x, y1: m.y, x2: target.x, y2: target.y }));
  });

  constructor() {
    void loadMap().then((s) => this.shapes.set(s));

    afterNextRender(() => {
      const svgEl = this.svg().nativeElement;
      this.zoomBehavior = zoom<SVGSVGElement, unknown>()
        .scaleExtent([1, 60])
        .translateExtent([
          [0, 0],
          [WIDTH, HEIGHT],
        ])
        .on('zoom', (event: { transform: ZoomTransform }) => this.transform.set(event.transform));
      const sel = select(svgEl).call(this.zoomBehavior);
      // d3-zoom ignore le clic qui termine un glissement : un simple toucher pose le repère.
      sel.on('click', (event: MouseEvent) => this.onClick(event));
      new ResizeObserver(() => {
        const w = svgEl.clientWidth || WIDTH;
        this.markerScale.set(Math.min(3, Math.max(0.7, WIDTH / w)));
      }).observe(svgEl);
      this.fitIfNeeded();
    });

    effect(() => {
      this.fitKey();
      this.markers();
      this.fitIfNeeded();
    });
  }

  protected zoomBy(factor: number): void {
    if (this.zoomBehavior) select(this.svg().nativeElement).transition().duration(250).call(this.zoomBehavior.scaleBy, factor);
  }

  protected reset(): void {
    if (this.zoomBehavior) select(this.svg().nativeElement).transition().duration(400).call(this.zoomBehavior.transform, zoomIdentity);
  }

  private onClick(event: MouseEvent): void {
    if (!this.interactive()) return;
    const svgEl = this.svg().nativeElement;
    const ctm = svgEl.getScreenCTM();
    if (!ctm) return;
    const pt = new DOMPoint(event.clientX, event.clientY).matrixTransform(ctm.inverse());
    const [px, py] = this.transform().invert([pt.x, pt.y]);
    const lonLat = projection.invert?.([px, py]);
    if (!lonLat || Number.isNaN(lonLat[0])) return;
    this.pick.emit({ lon: lonLat[0], lat: lonLat[1] });
  }

  /** Recentre la vue sur la cible et les repères (une fois par valeur de fitKey). */
  private fitIfNeeded(): void {
    const key = this.fitKey();
    if (!this.zoomBehavior || key === this.lastFit) return;
    this.lastFit = key;
    const svgSel = select(this.svg().nativeElement);
    const points = this.markers()
      .map((m) => projection([m.lon, m.lat]))
      .filter((p): p is [number, number] => !!p);
    if (!key || points.length === 0) {
      svgSel.transition().duration(500).call(this.zoomBehavior.transform, zoomIdentity);
      return;
    }
    const xs = points.map((p) => p[0]);
    const ys = points.map((p) => p[1]);
    const [x0, x1, y0, y1] = [Math.min(...xs), Math.max(...xs), Math.min(...ys), Math.max(...ys)];
    const pad = 60;
    const k = Math.max(1, Math.min(12, Math.min(WIDTH / (x1 - x0 + pad * 2), HEIGHT / (y1 - y0 + pad * 2))));
    const cx = (x0 + x1) / 2;
    const cy = (y0 + y1) / 2;
    const t = zoomIdentity.translate(WIDTH / 2, HEIGHT / 2).scale(k).translate(-cx, -cy);
    svgSel.transition().duration(900).call(this.zoomBehavior.transform, t);
  }
}
