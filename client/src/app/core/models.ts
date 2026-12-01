export type Phase =
  | 'Lobby'
  | 'Question'
  | 'Locked'
  | 'Reveal'
  | 'Finished'
  | 'Duos'
  | 'SynonymsIdle'
  | 'SynonymsReady'
  | 'SynonymsRunning'
  | 'SynonymsTurnEnd'
  | 'FlagsIntro'
  | 'FlagsShowing'
  | 'FlagsPicking'
  | 'FlagsRoundEnd'
  | 'FlagsResults'
  | 'VoicesIntro'
  | 'VoicesPlaying'
  | 'VoicesReview'
  | 'VoicesResults'
  | 'GeoIntro'
  | 'GeoPlaying'
  | 'GeoReveal'
  | 'GeoResults'
  | 'ChronoIntro'
  | 'ChronoPlaying'
  | 'ChronoReveal'
  | 'ChronoResults';

export interface ChronoEvent {
  id: number;
  label: string;
  year: number | null;
  emoji: string | null;
  imageUrl: string | null;
}

export interface ChronoSettings {
  roundSeconds: number;
  rounds: number;
  eventsPerRound: number;
}

export interface ChronoHost {
  round: number;
  roundsTotal: number;
  isWarmup: boolean;
  isTieBreak: boolean;
  events: ChronoEvent[];
  players: { id: string; pseudo: string; submitted: boolean; good: number | null }[];
  hasNextRound: boolean;
  losers: { id: string; pseudo: string }[];
  eliminatedPseudo: string | null;
  settings: ChronoSettings;
  canEditSettings: boolean;
}

export interface ChronoPlayer {
  round: number;
  roundsTotal: number;
  isWarmup: boolean;
  isTieBreak: boolean;
  participant: boolean;
  events: ChronoEvent[];
  myOrder: number[] | null;
  correctOrder: number[] | null;
  myGood: number | null;
  losers: string[];
  eliminatedPseudo: string | null;
}

/** -52 → « 52 av. J.-C. » */
export const formatYear = (year: number | null) =>
  year === null ? '' : year < 0 ? `${-year} av. J.-C.` : String(year);

export interface GeoPoint {
  lat: number;
  lon: number;
}

export interface GeoSettings {
  roundSeconds: number;
  rounds: number;
}

export interface GeoHost {
  round: number;
  roundsTotal: number;
  isWarmup: boolean;
  isTieBreak: boolean;
  cityName: string | null;
  target: GeoPoint | null;
  players: { id: string; pseudo: string; placed: boolean; guess: GeoPoint | null; distanceKm: number | null; points: number | null }[];
  hasNextRound: boolean;
  losers: { id: string; pseudo: string }[];
  eliminatedPseudo: string | null;
  settings: GeoSettings;
  canEditSettings: boolean;
}

export interface GeoPlayer {
  round: number;
  roundsTotal: number;
  isWarmup: boolean;
  isTieBreak: boolean;
  participant: boolean;
  cityName: string | null;
  myGuess: GeoPoint | null;
  target: GeoPoint | null;
  myDistanceKm: number | null;
  myPoints: number | null;
  losers: string[];
  eliminatedPseudo: string | null;
}

/** 1234.5 → « 1 235 km » */
export const formatKm = (km: number | null) =>
  km === null ? '—' : `${Math.round(km).toLocaleString('fr-FR')} km`;

export interface VoicesSettings {
  answerSeconds: number;
  timerAfterExtract: boolean;
}

export interface VoiceAnswer {
  playerId: string;
  pseudo: string;
  answered: boolean;
  text: string | null;
  validated: boolean | null;
}

export interface VoicesHost {
  round: number;
  roundsTotal: number;
  isWarmup: boolean;
  isTieBreak: boolean;
  audioUrl: string | null;
  timerStarted: boolean;
  answers: VoiceAnswer[];
  correctAnswer: string | null;
  hasNextRound: boolean;
  hasWarmup: boolean;
  hasTiebreakExtract: boolean;
  losers: { id: string; pseudo: string }[];
  eliminatedPseudo: string | null;
  settings: VoicesSettings;
  canEditSettings: boolean;
}

export interface VoicesPlayer {
  round: number;
  roundsTotal: number;
  isWarmup: boolean;
  isTieBreak: boolean;
  participant: boolean;
  myAnswer: string | null;
  timerStarted: boolean;
  correctAnswer: string | null;
  myValidated: boolean | null;
  losers: string[];
  eliminatedPseudo: string | null;
}

export interface FlagsSettings {
  flagSeconds: number;
  shownCount: number;
  correctCount: number;
  maxPicks: number;
  pickSeconds: number;
  rounds: number;
  lookalikes: boolean;
  harderFromRound2: boolean;
}

export interface FlagsHost {
  round: number;
  roundsTotal: number;
  isTieBreak: boolean;
  isWarmup: boolean;
  isHard: boolean;
  countdownMs: number;
  flagMs: number;
  shown: string[] | null;
  grid: string[] | null;
  correct: string[] | null;
  participants: { id: string; pseudo: string; picks: number }[];
  hasNextRound: boolean;
  losers: string[];
  eliminatedPseudo: string | null;
  settings: FlagsSettings;
  canEditSettings: boolean;
}

export interface FlagsPlayer {
  round: number;
  roundsTotal: number;
  isTieBreak: boolean;
  isWarmup: boolean;
  participant: boolean;
  maxPicks: number;
  grid: string[] | null;
  myPicks: string[];
  correct: string[] | null;
  myRoundScore: number | null;
  losers: string[];
  eliminatedPseudo: string | null;
}

export const flagUrl = (code: string) => `flags/${code}.svg`;

export interface TeamMember {
  id: string;
  pseudo: string;
}

export interface TeamDto {
  number: number;
  members: TeamMember[];
  found: number;
  turnsDone: number;
  turnsTotal: number;
}

export interface TurnDto {
  teamNumber: number;
  giverId: string;
  giverPseudo: string;
  guessers: string[];
  found: number;
  passed: number;
  wordSeq: number;
  seconds: number;
}

export interface TimerDto {
  durationMs: number;
  remainingMs: number;
}

export interface QuestionDto {
  index: number;
  count: number;
  text: string;
  choices: string[];
  duration: number;
}

export interface RankingEntry {
  rank: number;
  playerId: string;
  pseudo: string;
  score: number;
}

export interface HostPlayer {
  id: string;
  pseudo: string;
  connected: boolean;
  hasAnswered: boolean;
  eliminated: boolean;
}

export interface HostState {
  hasGame: boolean;
  code: string | null;
  joinUrl: string | null;
  contentTitle: string | null;
  contentError: string | null;
  phase: Phase;
  players: HostPlayer[];
  question: QuestionDto | null;
  correctAnswer: number | null;
  distribution: number[] | null;
  answersCount: number;
  timer: TimerDto | null;
  hasNextQuestion: boolean;
  scoresVisible: boolean;
  ranking: RankingEntry[] | null;
  teams: TeamDto[];
  turn: TurnDto | null;
  word: string | null;
  wordsLeft: number;
  allTurnsDone: boolean;
  flags: FlagsHost | null;
  voices: VoicesHost | null;
  geo: GeoHost | null;
  chrono: ChronoHost | null;
}

export interface PlayerState {
  joined: boolean;
  code: string | null;
  playerId: string | null;
  pseudo: string | null;
  phase: Phase;
  question: QuestionDto | null;
  myAnswer: number | null;
  correctAnswer: number | null;
  timer: TimerDto | null;
  scoresVisible: boolean;
  ranking: RankingEntry[] | null;
  myTeam: TeamDto | null;
  turn: TurnDto | null;
  role: 'giver' | 'guesser' | 'spectator' | null;
  word: string | null;
  eliminated: boolean;
  flags: FlagsPlayer | null;
  voices: VoicesPlayer | null;
  geo: GeoPlayer | null;
  chrono: ChronoPlayer | null;
}

export interface JoinResult {
  ok: boolean;
  playerId: string | null;
  error: string | null;
}

export const LETTERS = ['A', 'B', 'C', 'D'] as const;
