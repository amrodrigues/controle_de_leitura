import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable } from '@angular/core';
import {
  AuthResponse,
  Book,
  GoalProgress,
  Reading,
  ReadingStatus,
  ShelfPage,
} from './api.models';

@Injectable({ providedIn: 'root' })
export class ApiService {
  constructor(private readonly http: HttpClient) {}

  get hasSession(): boolean {
    return Boolean(sessionStorage.getItem('readingTrackerToken'));
  }

  get savedUser(): { id: string; name: string; email: string } | null {
    const stored = sessionStorage.getItem('readingTrackerUser');
    if (!stored) return null;

    try {
      const user: unknown = JSON.parse(stored);
      if (
        typeof user === 'object' &&
        user !== null &&
        'id' in user &&
        typeof user.id === 'string' &&
        'name' in user &&
        typeof user.name === 'string' &&
        'email' in user &&
        typeof user.email === 'string'
      ) {
        return { id: user.id, name: user.name, email: user.email };
      }
    } catch {
      this.clearSession();
      return null;
    }

    this.clearSession();
    return null;
  }

  startSession(response: AuthResponse): void {
    sessionStorage.setItem('readingTrackerToken', response.token);
    sessionStorage.setItem('readingTrackerUser', JSON.stringify(response.user));
  }

  clearSession(): void {
    sessionStorage.removeItem('readingTrackerToken');
    sessionStorage.removeItem('readingTrackerUser');
  }

  login(email: string, password: string) {
    return this.http.post<AuthResponse>('/api/auth/login', { email, password });
  }

  register(name: string, email: string, password: string) {
    return this.http.post<AuthResponse>('/api/auth/register', { name, email, password });
  }

  getBooks() {
    return this.http.get<Book[]>('/api/books');
  }

  createBook(book: Omit<Book, 'id'>) {
    return this.http.post<Book>('/api/books', book);
  }

  updateBook(id: string, book: Omit<Book, 'id'>) {
    return this.http.put<Book>(`/api/books/${id}`, book);
  }

  deleteBook(id: string) {
    return this.http.delete<void>(`/api/books/${id}`);
  }

  getShelf(page = 1, status?: ReadingStatus, year?: number) {
    let params = new HttpParams().set('page', page).set('pageSize', 100);
    if (status) params = params.set('status', status);
    if (year) params = params.set('year', year);
    return this.http.get<ShelfPage>('/api/readings', { params });
  }

  addToShelf(bookId: string) {
    return this.http.post<Reading>('/api/readings', { bookId });
  }

  updateStatus(
    id: string,
    status: ReadingStatus,
    dates: { startedAt?: string; finishedAt?: string } = {},
  ) {
    return this.http.patch<Reading>(`/api/readings/${id}/status`, { status, ...dates });
  }

  removeReading(id: string) {
    return this.http.delete<void>(`/api/readings/${id}`);
  }

  reread(bookId: string) {
    return this.http.post<Reading>(`/api/readings/reread/${bookId}`, {});
  }

  saveReview(id: string, rating: number, comment: string) {
    const body = { rating, comment: comment || null };
    return this.http.post(`/api/readings/${id}/review`, body);
  }

  updateReview(id: string, rating: number, comment: string) {
    const body = { rating, comment: comment || null };
    return this.http.put(`/api/readings/${id}/review`, body);
  }

  getGoal(year: number) {
    return this.http.get<GoalProgress>(`/api/goals/${year}/progress`);
  }

  createGoal(year: number, targetBooks: number) {
    return this.http.post<GoalProgress>('/api/goals', { year, targetBooks });
  }

  updateGoal(year: number, targetBooks: number) {
    return this.http.put<GoalProgress>(`/api/goals/${year}`, { targetBooks });
  }
}
