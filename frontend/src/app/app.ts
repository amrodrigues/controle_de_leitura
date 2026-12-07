import { HttpErrorResponse } from '@angular/common/http';
import { CommonModule } from '@angular/common';
import { Component, OnInit } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { ApiService } from './api.service';
import {
  AuthResponse,
  Book,
  GoalProgress,
  Reading,
  ReadingStatus,
  ShelfPage,
  UserResponse,
} from './api.models';

type Page = 'overview' | 'shelf' | 'books' | 'goals';
type AuthMode = 'login' | 'register';

@Component({
  imports: [CommonModule, FormsModule],
  selector: 'app-root',
  styleUrl: './app.css',
  templateUrl: './app.html',
})
export class App implements OnInit {
  user: UserResponse | null = null;
  page: Page = 'overview';
  authMode: AuthMode = 'login';
  error = '';
  success = '';
  busy = false;
  books: Book[] = [];
  shelf: ShelfPage = { items: [], page: 1, pageSize: 100, totalCount: 0, totalPages: 0 };
  goal: GoalProgress | null = null;
  goalYear = new Date().getFullYear();
  goalTarget = 12;
  statusFilter: ReadingStatus | '' = '';
  yearFilter = '';
  stats = { planned: 0, reading: 0, completed: 0 };
  readonly statuses: ReadingStatus[] = ['QueroLer', 'Lendo', 'Lido'];

  name = '';
  email = '';
  password = '';
  bookTitle = '';
  bookAuthor = '';
  bookPageCount = 1;
  editingBookId: string | null = null;
  finishDates: Record<string, string> = {};
  reviewRatings: Record<string, number> = {};
  reviewComments: Record<string, string> = {};
  reviewOpen: Record<string, boolean> = {};

  constructor(private readonly api: ApiService) {}

  ngOnInit(): void {
    this.user = this.api.savedUser;
    if (this.user) void this.loadInitialData();
  }

  get pageTitle(): string {
    return {
      overview: 'Visão geral',
      shelf: 'Minha estante',
      books: 'Meus livros',
      goals: 'Metas de leitura',
    }[this.page];
  }

  get greeting(): string {
    return this.user?.name.split(' ')[0] ?? 'leitora';
  }

  get initials(): string {
    return (this.user?.name ?? 'L')
      .split(' ')
      .filter(Boolean)
      .slice(0, 2)
      .map((part) => part[0].toUpperCase())
      .join('');
  }

  get goalProgressWidth(): number {
    return Math.min(this.goal?.completionPercentage ?? 0, 100);
  }

  async authenticate(): Promise<void> {
    this.error = '';
    this.success = '';
    this.busy = true;

    try {
      const request =
        this.authMode === 'login'
          ? this.api.login(this.email.trim(), this.password)
          : this.api.register(this.name.trim(), this.email.trim(), this.password);
      const response = await firstValueFrom(request);
      this.acceptSession(response);
      await this.loadInitialData();
      this.success = 'Que bom ter você por aqui!';
    } catch (error: unknown) {
      this.reportError(error);
    } finally {
      this.busy = false;
    }
  }

  logout(): void {
    this.api.clearSession();
    this.user = null;
    this.books = [];
    this.shelf = { items: [], page: 1, pageSize: 100, totalCount: 0, totalPages: 0 };
    this.goal = null;
    this.error = '';
    this.success = '';
    this.password = '';
  }

  async openPage(page: Page): Promise<void> {
    this.page = page;
    this.error = '';
    if (page === 'shelf') await this.loadShelf(1);
  }

  async loadInitialData(): Promise<void> {
    try {
      const [books, shelf, planned, reading, completed] = await Promise.all([
        firstValueFrom(this.api.getBooks()),
        firstValueFrom(this.api.getShelf()),
        firstValueFrom(this.api.getShelf(1, 'QueroLer')),
        firstValueFrom(this.api.getShelf(1, 'Lendo')),
        firstValueFrom(this.api.getShelf(1, 'Lido')),
      ]);
      this.books = books;
      this.shelf = shelf;
      this.stats = {
        planned: planned.totalCount,
        reading: reading.totalCount,
        completed: completed.totalCount,
      };
      this.prepareReadingForms(shelf.items);
      await this.loadGoal();
    } catch (error: unknown) {
      this.reportError(error);
    }
  }

  async loadGoal(): Promise<void> {
    try {
      this.goal = await firstValueFrom(this.api.getGoal(this.goalYear));
      this.goalTarget = this.goal.targetBooks;
    } catch (error: unknown) {
      if (error instanceof HttpErrorResponse && error.status === 404) {
        this.goal = null;
        this.goalTarget = 12;
        return;
      }
      throw error;
    }
  }

  async loadShelf(page: number): Promise<void> {
    try {
      const year = this.yearFilter ? Number(this.yearFilter) : undefined;
      this.shelf = await firstValueFrom(
        this.api.getShelf(page, this.statusFilter || undefined, year),
      );
      this.prepareReadingForms(this.shelf.items);
    } catch (error: unknown) {
      this.reportError(error);
    }
  }

  async applyShelfFilters(): Promise<void> {
    this.error = '';
    await this.loadShelf(1);
  }

  async saveBook(): Promise<void> {
    this.error = '';
    this.success = '';
    this.busy = true;
    const request = {
      title: this.bookTitle.trim(),
      author: this.bookAuthor.trim(),
      pageCount: Number(this.bookPageCount),
    };

    try {
      if (this.editingBookId) {
        await firstValueFrom(this.api.updateBook(this.editingBookId, request));
        this.success = 'Livro atualizado.';
      } else {
        await firstValueFrom(this.api.createBook(request));
        this.success = 'Livro adicionado ao catálogo.';
      }
      this.resetBookForm();
      await this.loadInitialData();
    } catch (error: unknown) {
      this.reportError(error);
    } finally {
      this.busy = false;
    }
  }

  editBook(book: Book): void {
    this.editingBookId = book.id;
    this.bookTitle = book.title;
    this.bookAuthor = book.author;
    this.bookPageCount = book.pageCount;
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  resetBookForm(): void {
    this.editingBookId = null;
    this.bookTitle = '';
    this.bookAuthor = '';
    this.bookPageCount = 1;
  }

  async deleteBook(book: Book): Promise<void> {
    if (!window.confirm(`Excluir "${book.title}" do catálogo?`)) return;
    try {
      await firstValueFrom(this.api.deleteBook(book.id));
      this.success = 'Livro excluído.';
      await this.loadInitialData();
    } catch (error: unknown) {
      this.reportError(error);
    }
  }

  async addToShelf(book: Book): Promise<void> {
    try {
      await firstValueFrom(this.api.addToShelf(book.id));
      this.success = `"${book.title}" foi para sua estante.`;
      await this.loadInitialData();
      this.page = 'shelf';
    } catch (error: unknown) {
      this.reportError(error);
    }
  }

  isOnShelf(bookId: string): boolean {
    return this.shelf.items.some((reading) => reading.bookId === bookId);
  }

  async advanceReading(reading: Reading): Promise<void> {
    try {
      if (reading.status === 'QueroLer') {
        await firstValueFrom(
          this.api.updateStatus(reading.id, 'Lendo', { startedAt: this.today() }),
        );
        this.success = `Você começou "${reading.bookTitle}".`;
      } else if (reading.status === 'Lendo') {
        const finishedAt = this.finishDates[reading.id];
        if (!finishedAt) {
          this.error = 'Informe a data de conclusão antes de marcar o livro como lido.';
          return;
        }
        await firstValueFrom(
          this.api.updateStatus(reading.id, 'Lido', {
            startedAt: reading.startedAt ?? undefined,
            finishedAt,
          }),
        );
        this.success = `Parabéns por concluir "${reading.bookTitle}"!`;
      }
      await this.loadInitialData();
      if (this.page === 'shelf') await this.loadShelf(this.shelf.page);
    } catch (error: unknown) {
      this.reportError(error);
    }
  }

  async removeReading(reading: Reading): Promise<void> {
    if (!window.confirm(`Remover "${reading.bookTitle}" da estante?`)) return;
    try {
      await firstValueFrom(this.api.removeReading(reading.id));
      this.success = 'Leitura removida da estante.';
      await this.loadInitialData();
      if (this.page === 'shelf') await this.loadShelf(1);
    } catch (error: unknown) {
      this.reportError(error);
    }
  }

  async reread(reading: Reading): Promise<void> {
    try {
      await firstValueFrom(this.api.reread(reading.bookId));
      this.success = `Uma nova leitura de "${reading.bookTitle}" foi criada.`;
      await this.loadInitialData();
      this.page = 'shelf';
    } catch (error: unknown) {
      this.reportError(error);
    }
  }

  async saveReview(reading: Reading): Promise<void> {
    try {
      const rating = Number(this.reviewRatings[reading.id] ?? 5);
      const comment = this.reviewComments[reading.id] ?? '';
      if (reading.review) {
        await firstValueFrom(this.api.updateReview(reading.id, rating, comment));
      } else {
        await firstValueFrom(this.api.saveReview(reading.id, rating, comment));
      }
      this.success = 'Sua avaliação foi salva.';
      await this.loadInitialData();
      if (this.page === 'shelf') await this.loadShelf(this.shelf.page);
    } catch (error: unknown) {
      this.reportError(error);
    }
  }

  async saveGoal(): Promise<void> {
    this.error = '';
    try {
      this.goal = this.goal
        ? await firstValueFrom(this.api.updateGoal(this.goalYear, Number(this.goalTarget)))
        : await firstValueFrom(this.api.createGoal(this.goalYear, Number(this.goalTarget)));
      this.goalTarget = this.goal.targetBooks;
      this.success = 'Sua meta foi salva.';
    } catch (error: unknown) {
      this.reportError(error);
    }
  }

  async changeGoalYear(): Promise<void> {
    this.error = '';
    try {
      await this.loadGoal();
    } catch (error: unknown) {
      this.reportError(error);
    }
  }

  statusLabel(status: ReadingStatus): string {
    return { QueroLer: 'Quero ler', Lendo: 'Lendo', Lido: 'Concluído' }[status];
  }

  statusAction(status: ReadingStatus): string {
    return status === 'QueroLer' ? 'Começar leitura' : 'Marcar como lido';
  }

  private acceptSession(response: AuthResponse): void {
    this.api.startSession(response);
    this.user = response.user;
    this.page = 'overview';
    this.password = '';
  }

  private prepareReadingForms(readings: Reading[]): void {
    for (const reading of readings) {
      this.finishDates[reading.id] ??= this.today();
      this.reviewRatings[reading.id] ??= reading.review?.rating ?? 5;
      this.reviewComments[reading.id] ??= reading.review?.comment ?? '';
    }
  }

  private today(): string {
    const now = new Date();
    const month = String(now.getMonth() + 1).padStart(2, '0');
    const day = String(now.getDate()).padStart(2, '0');
    return `${now.getFullYear()}-${month}-${day}`;
  }

  private reportError(error: unknown): void {
    if (error instanceof HttpErrorResponse) {
      if (error.status === 401) {
        this.api.clearSession();
        this.user = null;
      }
      this.error = this.getApiErrorMessage(error);
      return;
    }
    this.error = error instanceof Error ? error.message : 'Ocorreu um erro inesperado.';
  }

  private getApiErrorMessage(error: HttpErrorResponse): string {
    const body: unknown = error.error;
    if (typeof body === 'object' && body !== null) {
      if ('detail' in body && typeof body.detail === 'string') return body.detail;
      if ('title' in body && typeof body.title === 'string') {
        const validationErrors =
          'errors' in body && typeof body.errors === 'object' && body.errors !== null
            ? Object.values(body.errors).flat()
            : [];
        return validationErrors.length
          ? `${body.title} ${validationErrors.join(' ')}`
          : body.title;
      }
    }
    if (error.status === 0) {
      return 'Não foi possível conectar à API. Confira se ela está rodando em http://localhost:5000.';
    }
    return `A solicitação não foi concluída (HTTP ${error.status}).`;
  }
}
