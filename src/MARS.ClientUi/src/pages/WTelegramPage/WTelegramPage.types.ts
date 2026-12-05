export interface WTelegramClientStatus {
  isAuthenticated: boolean;
  userId?: number | null;
  username?: string | null;
  phone?: string | null;
  errorMessage?: string | null;
  isAwaitingCode: boolean;
}

export interface WTelegramOperationResult {
  success: boolean;
  message: string;
  errorDetails?: string | null;
  clientStatus?: WTelegramClientStatus | null;
}
