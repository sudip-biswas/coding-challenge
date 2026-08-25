import { TestBed } from '@angular/core/testing';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideHttpClient } from '@angular/common/http';
import { ApiService, EventWithCount, Rsvp } from './api.service';
import { environment } from '../../environments/environment';

const BASE = environment.apiBaseUrl;

describe('ApiService', () => {
  let api: ApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()]
    });

    api = TestBed.inject(ApiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reads the base URL from the generated environment', () => {
    expect(BASE).toContain('/api');
  });

  it('gets the event list', () => {
    const payload: EventWithCount[] = [{
      eventId: 1,
      name: 'Acoustic Night',
      description: null,
      eventDate: '2026-09-28T20:00:00',
      maxCapacity: 50,
      rsvpCount: 3,
      spotsRemaining: 47
    }];

    let received: EventWithCount[] | undefined;
    api.getEvents().subscribe((events) => (received = events));

    const request = http.expectOne(`${BASE}/events`);
    expect(request.request.method).toBe('GET');
    request.flush(payload);

    expect(received).toEqual(payload);
  });

  it('gets the RSVPs for one event', () => {
    api.getEventRsvps(7).subscribe();

    const request = http.expectOne(`${BASE}/events/7/rsvps`);
    expect(request.request.method).toBe('GET');
    request.flush([]);
  });

  it('gets the count for one event', () => {
    let count: number | undefined;
    api.getRsvpCount(7).subscribe((result) => (count = result.count));

    http.expectOne(`${BASE}/events/7/rsvps/count`).flush({ eventId: 7, count: 12 });

    expect(count).toBe(12);
  });

  it('posts an RSVP and exposes the status code', () => {
    const created: Rsvp = {
      rsvpId: 9,
      eventId: 1,
      fanName: 'Ava Chen',
      email: 'ava@example.com',
      createdAt: '2026-08-01T10:00:00'
    };

    let status: number | undefined;
    api.createRsvp({ eventId: 1, fanName: 'Ava Chen', email: 'ava@example.com' })
      .subscribe((response) => (status = response.status));

    const request = http.expectOne(`${BASE}/rsvp`);
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({
      eventId: 1,
      fanName: 'Ava Chen',
      email: 'ava@example.com'
    });
    request.flush(created, { status: 201, statusText: 'Created' });

    expect(status).toBe(201);
  });

  it('surfaces a 409 as an error with the API message', () => {
    let status: number | undefined;
    let message: string | undefined;

    api.createRsvp({ eventId: 3, fanName: 'Late', email: 'late@example.com' }).subscribe({
      next: () => fail('expected the conflict to reach the error handler'),
      error: (err) => {
        status = err.status;
        message = err.error?.message;
      }
    });

    http.expectOne(`${BASE}/rsvp`).flush(
      { message: 'Event 3 is at capacity.' },
      { status: 409, statusText: 'Conflict' }
    );

    expect(status).toBe(409);
    expect(message).toBe('Event 3 is at capacity.');
  });
});
