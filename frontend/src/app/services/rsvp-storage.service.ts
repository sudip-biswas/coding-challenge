import { Injectable, computed, signal } from '@angular/core';

/** One signup this browser is responsible for. */
export interface RsvpRecord {
  /** Kept alongside the name so "My RSVPs" needs no API call. */
  eventName: string;
  fanName: string;
  /** Shown in the list so a fan can tell which address they used. */
  email: string;
  /** ISO timestamp of when it was added, for ordering. */
  at: string;
}

/** An event's remembered signups, ready to render. */
export interface RsvpGroup {
  eventId: number;
  eventName: string;
  records: RsvpRecord[];
}

/**
 * Remembers who this browser has put on the list, so a refresh does not lose
 * the confirmation. Names and the address each person used are kept, since a
 * second signup needs a different email and the fan has to see which ones are
 * already taken.
 *
 * Every access is guarded: private windows, disabled site data and quota
 * failures all surface as exceptions, and none of them should break the page.
 * When storage is unavailable the signal still works for the current visit.
 */
@Injectable({ providedIn: 'root' })
export class RsvpStorageService {
  // Versioned, so a future shape change can be ignored rather than crash.
  private static readonly KEY = 'fanevents.rsvps.v1';

  private readonly state = signal<Map<number, RsvpRecord[]>>(new Map());

  /** All remembered signups, keyed by event id. */
  readonly rsvps = this.state.asReadonly();

  /** Grouped for display, most recently used event first. */
  readonly groups = computed<RsvpGroup[]>(() =>
    [...this.state().entries()]
      .map(([eventId, records]) => ({
        eventId,
        eventName: records[0]?.eventName || `Event ${eventId}`,
        records
      }))
      .sort((a, b) => lastAt(b.records).localeCompare(lastAt(a.records))));

  readonly total = computed(() =>
    [...this.state().values()].reduce((sum, records) => sum + records.length, 0));

  constructor() {
    this.state.set(this.load());
  }

  recordsFor(eventId: number): RsvpRecord[] {
    return this.state().get(eventId) ?? [];
  }

  /** Appends a signup. */
  add(eventId: number, record: RsvpRecord): void {
    const all = this.read();
    all[eventId] = [...(all[eventId] ?? []), record];
    this.write(all);
    this.state.set(this.toMap(all));
  }

  /** Forgets this browser's signups for one event. The server keeps its rows. */
  clear(eventId: number): void {
    const all = this.read();
    delete all[eventId];
    this.write(all);
    this.state.set(this.toMap(all));
  }

  /** Forgets everything this browser remembers. */
  clearAll(): void {
    this.write({});
    this.state.set(new Map());
  }

  private load(): Map<number, RsvpRecord[]> {
    return this.toMap(this.read());
  }

  private toMap(all: Record<string, RsvpRecord[]>): Map<number, RsvpRecord[]> {
    const result = new Map<number, RsvpRecord[]>();

    for (const [key, records] of Object.entries(all)) {
      const eventId = Number(key);
      if (Number.isInteger(eventId) && records.length > 0) {
        result.set(eventId, records);
      }
    }

    return result;
  }

  private read(): Record<string, RsvpRecord[]> {
    try {
      const raw = localStorage.getItem(RsvpStorageService.KEY);
      if (!raw) {
        return {};
      }

      const parsed: unknown = JSON.parse(raw);
      if (parsed === null || typeof parsed !== 'object' || Array.isArray(parsed)) {
        return {};
      }

      // Anything can end up in localStorage — another tab, an older build, a
      // person with devtools open. Keep only entries that still make sense.
      const clean: Record<string, RsvpRecord[]> = {};

      for (const [key, value] of Object.entries(parsed as Record<string, unknown>)) {
        if (!Array.isArray(value)) {
          continue;
        }

        const records = value
          .filter((entry): entry is Partial<RsvpRecord> =>
            entry !== null &&
            typeof entry === 'object' &&
            typeof (entry as RsvpRecord).fanName === 'string' &&
            (entry as RsvpRecord).fanName.length > 0)
          .map((entry) => ({
            // Records written by an earlier build still render.
            eventName: typeof entry.eventName === 'string' ? entry.eventName : `Event ${key}`,
            fanName: entry.fanName as string,
            email: typeof entry.email === 'string' ? entry.email : '',
            at: typeof entry.at === 'string' ? entry.at : ''
          }));

        if (records.length > 0) {
          clean[key] = records;
        }
      }

      return clean;
    } catch {
      return {};
    }
  }

  private write(all: Record<string, RsvpRecord[]>): void {
    try {
      localStorage.setItem(RsvpStorageService.KEY, JSON.stringify(all));
    } catch {
      // Out of quota or storage denied: the page still works, it just forgets.
    }
  }
}

function lastAt(records: RsvpRecord[]): string {
  return records[records.length - 1]?.at ?? '';
}
