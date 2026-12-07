export interface UserResponse {
  id: string;
  name: string;
  email: string;
}

export interface AuthResponse {
  token: string;
  expiresAt: string;
  user: UserResponse;
}

export interface Book {
  id: string;
  title: string;
  author: string;
  pageCount: number;
}

export interface Review {
  id: string;
  readingId: string;
  rating: number;
  comment: string | null;
  updatedAt: string;
}

export type ReadingStatus = 'QueroLer' | 'Lendo' | 'Lido';

export interface Reading {
  id: string;
  bookId: string;
  bookTitle: string;
  bookAuthor: string;
  pageCount: number;
  status: ReadingStatus;
  startedAt: string | null;
  finishedAt: string | null;
  review: Review | null;
  history: ReadingHistory[];
}

export interface ReadingHistory {
  id: string;
  status: ReadingStatus;
  startedAt: string | null;
  finishedAt: string | null;
  review: Review | null;
}

export interface ShelfPage {
  items: Reading[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface GoalProgress {
  year: number;
  targetBooks: number;
  completedBooks: number;
  completionPercentage: number;
  remainingBooks: number;
  remainingMonths: number;
  requiredMonthlyAverage: number;
}
