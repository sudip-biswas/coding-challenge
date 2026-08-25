import { Injectable } from '@angular/core';
import { HttpClient, HttpResponse } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';

// Generated from the repository-root .env at build time — see
// frontend/scripts/generate-environment.mjs.
const API_BASE = environment.apiBaseUrl;

/** An event plus its live RSVP tally — GET /api/events. */
export interface EventWithCount {
  eventId: number;
  name: string;
  description: string | null;
  eventDate: string;
  maxCapacity: number;
  rsvpCount: number;
  spotsRemaining: number;
}

/** A row from the rsvps table — GET /api/events/:id/rsvps. */
export interface Rsvp {
  rsvpId: number;
  eventId: number;
  fanName: string;
  email: string;
  createdAt: string;
}

/** Body of POST /api/rsvp. */
export interface RsvpRequest {
  eventId: number;
  fanName: string;
  email: string;
}

/** GET /api/events/:id/rsvps/count. */
export interface RsvpCount {
  eventId: number;
  count: number;
}

/** Shape of the error bodies the API returns for 400/404/409. */
export interface ApiError {
  message?: string;
}

@Injectable({ providedIn: 'root' })
export class ApiService {
  constructor(private http: HttpClient) {}

  /** GET /api/events — returns all events with RSVP counts. */
  getEvents(): Observable<EventWithCount[]> {
    return this.http.get<EventWithCount[]>(`${API_BASE}/events`);
  }

  /** GET /api/events/:id/rsvps — returns RSVPs for one event, newest first. */
  getEventRsvps(eventId: number): Observable<Rsvp[]> {
    return this.http.get<Rsvp[]>(`${API_BASE}/events/${eventId}/rsvps`);
  }

  /** GET /api/events/:id/rsvps/count — just the tally, for refreshing one card. */
  getRsvpCount(eventId: number): Observable<RsvpCount> {
    return this.http.get<RsvpCount>(`${API_BASE}/events/${eventId}/rsvps/count`);
  }

  /** POST /api/rsvp — submits a new RSVP. */
  createRsvp(payload: RsvpRequest): Observable<HttpResponse<Rsvp>> {
    return this.http.post<Rsvp>(`${API_BASE}/rsvp`, payload, { observe: 'response' });
  }
}
