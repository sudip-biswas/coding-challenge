import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideHttpClient } from '@angular/common/http';
import { EventsComponent } from './events.component';
import { EventWithCount } from '../../services/api.service';
import { environment } from '../../../environments/environment';

const BASE = environment.apiBaseUrl;
const STORAGE_KEY = 'fanevents.rsvps.v1';

const EVENTS: EventWithCount[] = [
  {
    eventId: 1,
    name: 'Summer Soundwave Festival',
    description: 'An outdoor music festival across 3 stages.',
    eventDate: '2026-09-15T18:00:00',
    maxCapacity: 200,
    rsvpCount: 5,
    spotsRemaining: 195
  },
  {
    eventId: 2,
    name: 'Acoustic Night at The Venue',
    description: 'An intimate acoustic session.',
    eventDate: '2026-09-28T20:00:00',
    maxCapacity: 50,
    rsvpCount: 47,
    spotsRemaining: 3
  },
  {
    eventId: 3,
    name: 'Meet & Greet — VIP Experience',
    description: 'Exclusive meet and greet.',
    eventDate: '2026-10-05T15:00:00',
    maxCapacity: 20,
    rsvpCount: 20,
    spotsRemaining: 0
  }
];

describe('EventsComponent', () => {
  let fixture: ComponentFixture<EventsComponent>;
  let component: EventsComponent;
  let http: HttpTestingController;

  /**
   * Renders the component with the event list already loaded. The response is
   * a copy: the component updates counts in place, and a shared object would
   * leak a sold-out event into whichever spec runs next.
   */
  function load(events: EventWithCount[] = EVENTS): void {
    fixture.detectChanges();
    http.expectOne(`${BASE}/events`).flush(events.map((event) => ({ ...event })));
    fixture.detectChanges();
  }

  function text(): string {
    return (fixture.nativeElement as HTMLElement).textContent ?? '';
  }

  function cards(): HTMLElement[] {
    return Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('.event-card'));
  }

  function buttonWithText(label: string): HTMLButtonElement | undefined {
    return Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll('button')
    ).find((button) => (button.textContent ?? '').trim().startsWith(label));
  }

  function buttonInCard(index: number, label: string): HTMLButtonElement | undefined {
    return Array.from(cards()[index].querySelectorAll('button'))
      .find((button) => (button.textContent ?? '').trim().startsWith(label));
  }

  beforeEach(() => {
    localStorage.removeItem(STORAGE_KEY);

    TestBed.configureTestingModule({
      imports: [EventsComponent],
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });

    fixture = TestBed.createComponent(EventsComponent);
    component = fixture.componentInstance;
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    localStorage.removeItem(STORAGE_KEY);
    http.verify();
  });

  // ─── Loading, error, empty ───────────────────────────────────────────────

  it('shows a loading state before the events arrive', () => {
    fixture.detectChanges();

    expect(component.isLoading).toBeTrue();
    expect(text()).toContain('Loading events');

    http.expectOne(`${BASE}/events`).flush(EVENTS);
  });

  it('renders a card per event once loaded', () => {
    load();

    expect(cards().length).toBe(3);
    expect(text()).toContain('Summer Soundwave Festival');
    expect(component.isLoading).toBeFalse();
  });

  it('shows an empty state when there are no events', () => {
    load([]);

    expect(cards().length).toBe(0);
    expect(text()).toContain('No shows are on the list yet');
  });

  it('explains a failed load and offers a retry', () => {
    fixture.detectChanges();
    http.expectOne(`${BASE}/events`).flush(
      { message: 'Database is down.' },
      { status: 500, statusText: 'Server Error' }
    );
    fixture.detectChanges();

    expect(text()).toContain('Database is down.');

    buttonWithText('Try again')!.click();
    fixture.detectChanges();

    http.expectOne(`${BASE}/events`).flush(EVENTS);
  });

  it('names the offline case specifically', () => {
    fixture.detectChanges();
    http.expectOne(`${BASE}/events`).error(new ProgressEvent('network'), { status: 0 });
    fixture.detectChanges();

    expect(text()).toContain('Could not reach the server');
  });

  // ─── Capacity ────────────────────────────────────────────────────────────

  it('marks a full event as sold out and disables its button', () => {
    load();

    const soldOut = cards()[2];
    expect(soldOut.querySelector('.stamp')?.textContent).toContain('Sold out');
    expect(soldOut.querySelector<HTMLButtonElement>('.button')?.disabled).toBeTrue();
  });

  it('leaves an event with room open for signups', () => {
    load();

    expect(cards()[0].querySelector('.stamp')).toBeNull();
    expect(cards()[0].querySelector<HTMLButtonElement>('.button')?.disabled).toBeFalse();
  });

  it('fills every tick only when the event is sold out', () => {
    load();

    expect(component.filledTicks(component.events[2])).toBe(component.ticks.length);
    // 47/50 is nearly full, but a spot remains — the row must still show a gap.
    expect(component.filledTicks(component.events[1])).toBeLessThan(component.ticks.length);
  });

  it('shows at least one tick for a single signup in a big room', () => {
    const barelyStarted: EventWithCount = { ...EVENTS[0], rsvpCount: 1, spotsRemaining: 199 };

    expect(component.filledTicks(barelyStarted)).toBe(1);
  });

  // ─── Search ──────────────────────────────────────────────────────────────

  it('filters the list as you search', () => {
    load();

    component.onSearch('acoustic');
    fixture.detectChanges();

    expect(cards().length).toBe(1);
    expect(text()).toContain('Acoustic Night at The Venue');
  });

  it('matches loosely rather than exactly', () => {
    load();

    component.onSearch('acst');
    fixture.detectChanges();

    // Loose matching also finds those letters scattered through other
    // descriptions — what matters is that the real match ranks first.
    expect(component.visibleEvents[0].eventId).toBe(2);
  });

  it('says so when nothing matches', () => {
    load();

    component.onSearch('zzzz');
    fixture.detectChanges();

    expect(cards().length).toBe(0);
    expect(text()).toContain('Nothing matches');
  });

  it('restores the full list when the search is cleared', () => {
    load();
    component.onSearch('vip');
    fixture.detectChanges();

    component.clearSearch();
    fixture.detectChanges();

    expect(cards().length).toBe(3);
  });

  it('sends a stray keystroke to the search box', () => {
    load();

    document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'a', bubbles: true }));
    fixture.detectChanges();

    expect(component.searchTerm).toBe('a');
    expect(document.activeElement).toBe(
      (fixture.nativeElement as HTMLElement).querySelector('#event-search'));
  });

  it('leaves keyboard shortcuts alone', () => {
    load();

    document.body.dispatchEvent(
      new KeyboardEvent('keydown', { key: 'a', ctrlKey: true, bubbles: true }));
    fixture.detectChanges();

    expect(component.searchTerm).toBe('');
  });

  it('does not hijack typing inside the RSVP form', () => {
    load();
    component.openRsvpForm(1);
    fixture.detectChanges();

    const nameField = (fixture.nativeElement as HTMLElement)
      .querySelector<HTMLInputElement>('#fanName-1')!;
    nameField.dispatchEvent(new KeyboardEvent('keydown', { key: 'a', bubbles: true }));
    fixture.detectChanges();

    expect(component.searchTerm).toBe('');
  });

  it('clears the search on Escape', () => {
    load();
    component.onSearch('vip');
    fixture.detectChanges();

    document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    fixture.detectChanges();

    expect(component.searchTerm).toBe('');
  });

  // ─── RSVP form ───────────────────────────────────────────────────────────

  it('opens a form for the chosen event only', () => {
    load();

    buttonWithText('Add me to the list')!.click();
    fixture.detectChanges();

    expect(cards()[0].querySelector('.rsvp-form')).not.toBeNull();
    expect(cards()[1].querySelector('.rsvp-form')).toBeNull();
  });

  it('refuses to submit an empty form and says why', () => {
    load();
    component.openRsvpForm(1);
    fixture.detectChanges();

    cards()[0].querySelector('form')!.dispatchEvent(new Event('submit'));
    fixture.detectChanges();

    expect(text()).toContain('Your name is required.');
    expect(text()).toContain('An email address is required.');
    http.expectNone(`${BASE}/rsvp`);
  });

  it('rejects a malformed email before calling the API', () => {
    load();
    component.openRsvpForm(1);
    component.stateFor(1).form.setValue({ fanName: 'Ava Chen', email: 'not-an-email' });
    fixture.detectChanges();

    component.submitRsvp(component.events[0]);
    fixture.detectChanges();

    expect(text()).toContain('valid email address');
    http.expectNone(`${BASE}/rsvp`);
  });

  it('posts a valid RSVP and confirms it', () => {
    load();
    component.openRsvpForm(1);
    component.stateFor(1).form.setValue({ fanName: 'Ava Chen', email: 'ava@example.com' });

    component.submitRsvp(component.events[0]);

    const post = http.expectOne(`${BASE}/rsvp`);
    expect(post.request.body).toEqual({
      eventId: 1,
      fanName: 'Ava Chen',
      email: 'ava@example.com'
    });
    post.flush({}, { status: 201, statusText: 'Created' });
    http.expectOne(`${BASE}/events/1/rsvps/count`).flush({ eventId: 1, count: 6 });
    fixture.detectChanges();

    expect(text()).toContain("You're on the list");
    expect(cards()[0].querySelector('.rsvp-form')).toBeNull();
  });

  it('updates the count from the server after a signup', () => {
    load();
    component.openRsvpForm(1);
    component.stateFor(1).form.setValue({ fanName: 'Ava Chen', email: 'ava@example.com' });
    component.submitRsvp(component.events[0]);

    http.expectOne(`${BASE}/rsvp`).flush({}, { status: 201, statusText: 'Created' });
    http.expectOne(`${BASE}/events/1/rsvps/count`).flush({ eventId: 1, count: 6 });
    fixture.detectChanges();

    expect(component.events[0].rsvpCount).toBe(6);
    expect(component.events[0].spotsRemaining).toBe(194);
  });

  it('shows the API message when the event fills up first', () => {
    load();
    component.openRsvpForm(2);
    component.stateFor(2).form.setValue({ fanName: 'Late Fan', email: 'late@example.com' });
    component.submitRsvp(component.events[1]);

    http.expectOne(`${BASE}/rsvp`).flush(
      { message: 'Event 2 is at capacity.' },
      { status: 409, statusText: 'Conflict' }
    );
    // A 409 also refreshes the count, since the one on screen is stale.
    http.expectOne(`${BASE}/events/2/rsvps/count`).flush({ eventId: 2, count: 50 });
    fixture.detectChanges();

    expect(text()).toContain('Event 2 is at capacity.');
    expect(component.events[1].spotsRemaining).toBe(0);
  });

  it('keeps the form open after a failure so the details can be fixed', () => {
    load();
    component.openRsvpForm(1);
    component.stateFor(1).form.setValue({ fanName: 'Ava Chen', email: 'ava@example.com' });
    component.submitRsvp(component.events[0]);

    http.expectOne(`${BASE}/rsvp`).flush(
      { message: 'This email has already RSVP\'d to this event.' },
      { status: 409, statusText: 'Conflict' }
    );
    http.expectOne(`${BASE}/events/1/rsvps/count`).flush({ eventId: 1, count: 5 });
    fixture.detectChanges();

    expect(component.stateFor(1).isOpen).toBeTrue();
    expect(text()).toContain('already RSVP');
  });

  // ─── Remembered signups ──────────────────────────────────────────────────

  function rsvp(eventId: number, fanName: string, email: string, count: number): void {
    component.openRsvpForm(eventId);
    component.stateFor(eventId).form.setValue({ fanName, email });
    component.submitRsvp(component.events.find((e) => e.eventId === eventId)!);

    http.expectOne(`${BASE}/rsvp`).flush({}, { status: 201, statusText: 'Created' });
    http.expectOne(`${BASE}/events/${eventId}/rsvps/count`).flush({ eventId, count });
    fixture.detectChanges();
  }

  it('lists the name and email it remembered', () => {
    load();

    rsvp(1, 'Ava Chen', 'ava@example.com', 6);

    const confirmed = cards()[0].querySelector('.confirmed')!;
    expect(confirmed.textContent).toContain('Ava Chen');
    expect(confirmed.textContent).toContain('ava@example.com');
  });

  it('offers to add a companion once someone is on the list', () => {
    load();

    rsvp(1, 'Ava Chen', 'ava@example.com', 6);

    expect(buttonInCard(0, 'Add someone else')).toBeDefined();
    expect(buttonInCard(0, 'Add me to the list')).toBeUndefined();
    // Other cards are untouched.
    expect(buttonInCard(1, 'Add me to the list')).toBeDefined();
  });

  it('remembers companions alongside the first signup', () => {
    load();

    rsvp(1, 'Ava Chen', 'ava@example.com', 6);
    rsvp(1, 'Ben Okafor', 'ben@example.com', 7);

    const confirmed = cards()[0].querySelector('.confirmed')!;
    expect(confirmed.textContent).toContain('Ava Chen');
    expect(confirmed.textContent).toContain('Ben Okafor');
    expect(component.confirmationsFor(1).length).toBe(2);
  });

  it('greets a companion differently from the first signup', () => {
    load();

    rsvp(1, 'Ava Chen', 'ava@example.com', 6);
    rsvp(1, 'Ben Okafor', 'ben@example.com', 7);

    expect(text()).toContain('Ben Okafor is on the list too.');
  });

  it('restores remembered signups after a reload', () => {
    localStorage.setItem(STORAGE_KEY, JSON.stringify({
      1: [{
        eventName: 'Summer Soundwave Festival',
        fanName: 'Ava Chen',
        email: 'ava@example.com',
        at: '2026-08-01T10:00:00.000Z'
      }]
    }));

    // A fresh component is what a refresh produces.
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      imports: [EventsComponent],
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });
    fixture = TestBed.createComponent(EventsComponent);
    component = fixture.componentInstance;
    http = TestBed.inject(HttpTestingController);

    load();

    expect(cards()[0].querySelector('.confirmed')?.textContent).toContain('Ava Chen');
    expect(buttonInCard(0, 'Add someone else')).toBeDefined();
  });

  it('does not offer a companion slot on a sold-out event', () => {
    load();

    expect(cards()[2].querySelector('.rsvp-form')).toBeNull();
    expect(cards()[2].querySelector<HTMLButtonElement>('.button')?.textContent)
      .toContain('The list is full');
  });
});
