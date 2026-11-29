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
  | 'FlagsResults';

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
}

export interface JoinResult {
  ok: boolean;
  playerId: string | null;
  error: string | null;
}

export const LETTERS = ['A', 'B', 'C', 'D'] as const;
