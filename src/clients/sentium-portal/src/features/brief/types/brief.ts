export type DailyBriefTone = "Neutral" | "Good" | "Warning" | "Critical";

export type DailyBriefState = "Pending" | "Generating" | "Ready";

export interface DailyBriefItem {
  text: string;
  tone: DailyBriefTone;
  detail: string | null;
  link: string | null;
}

export interface DailyBriefSection {
  key: string;
  title: string;
  items: DailyBriefItem[];
}

export interface DailyBrief {
  /** Today in the user's time zone (yyyy-mm-dd). */
  date: string;
  state: DailyBriefState;
  /** The model's summary; null when it was unavailable or there is no brief yet. */
  narrative: string | null;
  sections: DailyBriefSection[];
  generatedAt: string | null;
  scheduledFor: string;
  /** Whether a brief is written each morning; when off, only on request. */
  isScheduled: boolean;
}
