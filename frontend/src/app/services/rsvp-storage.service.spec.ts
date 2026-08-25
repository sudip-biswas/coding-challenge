import { TestBed } from '@angular/core/testing';
import { RsvpStorageService, RsvpRecord } from './rsvp-storage.service';

const KEY = 'fanevents.rsvps.v1';

function record(overrides: Partial<RsvpRecord> = {}): RsvpRecord {
  return {
    eventName: 'Acoustic Night',
    fanName: 'Ava Chen',
    email: 'ava@example.com',
    at: '2026-08-01T10:00:00.000Z',
    ...overrides
  };
}

describe('RsvpStorageService', () => {
  let service: RsvpStorageService;

  beforeEach(() => {
    localStorage.removeItem(KEY);
    TestBed.configureTestingModule({});
    service = TestBed.inject(RsvpStorageService);
  });

  afterEach(() => localStorage.removeItem(KEY));

  it('starts empty', () => {
    expect(service.total()).toBe(0);
    expect(service.groups()).toEqual([]);
    expect(service.recordsFor(1)).toEqual([]);
  });

  it('remembers a signup', () => {
    service.add(1, record());

    expect(service.total()).toBe(1);
    expect(service.recordsFor(1)[0].fanName).toBe('Ava Chen');
    expect(service.recordsFor(1)[0].email).toBe('ava@example.com');
  });

  it('appends companions to the same event', () => {
    service.add(1, record());
    service.add(1, record({ fanName: 'Ben Okafor', email: 'ben@example.com' }));

    expect(service.recordsFor(1).map((r) => r.fanName)).toEqual(['Ava Chen', 'Ben Okafor']);
    expect(service.total()).toBe(2);
  });

  it('keeps events apart', () => {
    service.add(1, record());
    service.add(2, record({ eventName: 'VIP', fanName: 'Cara' }));

    expect(service.recordsFor(1).length).toBe(1);
    expect(service.recordsFor(2).length).toBe(1);
    expect(service.groups().length).toBe(2);
  });

  it('survives a page reload', () => {
    service.add(1, record());

    // A fresh instance is what a refresh produces.
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({});
    const reloaded = TestBed.inject(RsvpStorageService);

    expect(reloaded.recordsFor(1)[0].fanName).toBe('Ava Chen');
    expect(reloaded.recordsFor(1)[0].email).toBe('ava@example.com');
  });

  it('clears one event without touching the others', () => {
    service.add(1, record());
    service.add(2, record({ fanName: 'Cara' }));

    service.clear(1);

    expect(service.recordsFor(1)).toEqual([]);
    expect(service.recordsFor(2).length).toBe(1);
  });

  it('clears everything', () => {
    service.add(1, record());
    service.add(2, record());

    service.clearAll();

    expect(service.total()).toBe(0);
    expect(localStorage.getItem(KEY)).toBe('{}');
  });

  it('groups newest activity first', () => {
    service.add(1, record({ at: '2026-08-01T10:00:00.000Z' }));
    service.add(2, record({ eventName: 'VIP', at: '2026-08-09T10:00:00.000Z' }));

    expect(service.groups().map((g) => g.eventId)).toEqual([2, 1]);
  });

  it('ignores unparseable storage', () => {
    localStorage.setItem(KEY, 'not json');

    TestBed.resetTestingModule();
    TestBed.configureTestingModule({});

    expect(TestBed.inject(RsvpStorageService).total()).toBe(0);
  });

  it('drops entries that are not signups', () => {
    localStorage.setItem(KEY, JSON.stringify({ 1: [{ nonsense: true }, { fanName: 'Ava' }] }));

    TestBed.resetTestingModule();
    TestBed.configureTestingModule({});
    const loaded = TestBed.inject(RsvpStorageService);

    expect(loaded.total()).toBe(1);
    expect(loaded.recordsFor(1)[0].fanName).toBe('Ava');
  });

  it('renders records written before emails were stored', () => {
    localStorage.setItem(KEY, JSON.stringify({ 1: [{ fanName: 'Ava', at: '' }] }));

    TestBed.resetTestingModule();
    TestBed.configureTestingModule({});
    const loaded = TestBed.inject(RsvpStorageService);

    expect(loaded.recordsFor(1)[0].email).toBe('');
    expect(loaded.recordsFor(1)[0].eventName).toBe('Event 1');
  });

  it('keeps working when storage throws', () => {
    const setItem = spyOn(localStorage, 'setItem').and.throwError('QuotaExceededError');

    expect(() => service.add(1, record())).not.toThrow();
    expect(setItem).toHaveBeenCalled();
    // The visit still shows what was just added, it simply will not survive.
    expect(service.total()).toBe(1);
  });
});
