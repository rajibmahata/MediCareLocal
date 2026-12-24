import { AppLogEntry, AppLogLevel, AppLogCategory, AppLogStats } from '../types';

class LoggerService {
  private logs: AppLogEntry[] = [];
  private maxLogs: number = 1000;
  private listeners: Array<(log: AppLogEntry) => void> = [];

  constructor() {
    this.initDefaultLogs();
  }

  private initDefaultLogs() {
    this.logs = [];
    this.info('SYSTEM', 'Log started.');
  }

  public log(entry: Omit<AppLogEntry, 'id' | 'timestamp' | 'timestampMs' | 'traceId'> & { traceId?: string; id?: string }): AppLogEntry {
    const now = Date.now();
    const fullEntry: AppLogEntry = {
      ...entry,
      id: entry.id || `log_${Math.random().toString(36).substring(2, 9)}_${now}`,
      timestamp: new Date(now).toISOString(),
      timestampMs: now,
      traceId: entry.traceId || `tr_${Math.random().toString(36).substring(2, 8)}`,
    };

    // Prepend to newest first
    this.logs.unshift(fullEntry);

    // Keep within bounds
    if (this.logs.length > this.maxLogs) {
      this.logs = this.logs.slice(0, this.maxLogs);
    }

    // Notify listeners (UI subscriptions)
    this.listeners.forEach((listener) => {
      try {
        listener(fullEntry);
      } catch {
        // Ignore subscriber errors
      }
    });

    return fullEntry;
  }

  public info(category: AppLogCategory, message: string, meta?: Record<string, any>, source: 'server' | 'client' = 'server') {
    return this.log({ level: 'INFO', category, message, source, metadata: meta });
  }

  public warn(category: AppLogCategory, message: string, meta?: Record<string, any>, source: 'server' | 'client' = 'server') {
    return this.log({ level: 'WARN', category, message, source, metadata: meta });
  }

  public error(category: AppLogCategory, message: string, stackTrace?: string, meta?: Record<string, any>, source: 'server' | 'client' = 'server') {
    return this.log({ level: 'ERROR', category, message, stackTrace, source, metadata: meta });
  }

  public audit(category: AppLogCategory, message: string, actorId: string, actorType: AppLogEntry['actorType'], meta?: Record<string, any>) {
    return this.log({ level: 'AUDIT', category, message, source: 'server', actorId, actorType, metadata: meta });
  }

  public http(method: string, url: string, statusCode: number, durationMs: number, ip?: string, userAgent?: string, meta?: Record<string, any>) {
    const level: AppLogLevel = statusCode >= 500 ? 'ERROR' : statusCode >= 400 ? 'WARN' : 'ACCESS';
    const category: AppLogCategory = url.startsWith('/api/auth')
      ? 'AUTH'
      : url.startsWith('/api/bookings')
      ? 'BOOKING'
      : url.startsWith('/api/privacy')
      ? 'DPDP_PRIVACY'
      : 'HTTP';

    return this.log({
      level,
      category,
      message: `${method} ${url} - ${statusCode} (${durationMs}ms)`,
      source: 'server',
      method,
      url,
      statusCode,
      durationMs,
      ip,
      userAgent,
      metadata: meta,
    });
  }

  public getLogs(options?: {
    level?: AppLogLevel;
    category?: AppLogCategory;
    search?: string;
    limit?: number;
    sinceMs?: number;
  }): AppLogEntry[] {
    let result = [...this.logs];

    if (options?.level) {
      result = result.filter((l) => l.level === options.level);
    }

    if (options?.category) {
      result = result.filter((l) => l.category === options.category);
    }

    if (options?.sinceMs) {
      result = result.filter((l) => l.timestampMs >= options.sinceMs!);
    }

    if (options?.search) {
      const q = options.search.toLowerCase();
      result = result.filter(
        (l) =>
          l.message.toLowerCase().includes(q) ||
          l.traceId.toLowerCase().includes(q) ||
          l.category.toLowerCase().includes(q) ||
          (l.url && l.url.toLowerCase().includes(q)) ||
          (l.ip && l.ip.includes(q)) ||
          (l.actorId && l.actorId.toLowerCase().includes(q))
      );
    }

    if (options?.limit && options.limit > 0) {
      result = result.slice(0, options.limit);
    }

    return result;
  }

  public getStats(): AppLogStats {
    const totalCount = this.logs.length;
    const now = Date.now();
    const oneHourAgo = now - 3600 * 1000;

    let infoCount = 0;
    let warnCount = 0;
    let errorCount = 0;
    let auditCount = 0;
    let accessCount = 0;
    let requestsLastHour = 0;

    const categoryBreakdown: Record<string, number> = {};
    const httpDurations: number[] = [];

    for (const log of this.logs) {
      if (log.level === 'INFO') infoCount++;
      else if (log.level === 'WARN') warnCount++;
      else if (log.level === 'ERROR') errorCount++;
      else if (log.level === 'AUDIT') auditCount++;
      else if (log.level === 'ACCESS') accessCount++;

      categoryBreakdown[log.category] = (categoryBreakdown[log.category] || 0) + 1;

      if (log.timestampMs >= oneHourAgo) {
        requestsLastHour++;
      }

      if (typeof log.durationMs === 'number') {
        httpDurations.push(log.durationMs);
      }
    }

    const avgDurationMs =
      httpDurations.length > 0
        ? Math.round(httpDurations.reduce((a, b) => a + b, 0) / httpDurations.length)
        : 0;

    httpDurations.sort((a, b) => a - b);
    const p95Idx = Math.floor(httpDurations.length * 0.95);
    const p95DurationMs = httpDurations.length > 0 ? httpDurations[p95Idx] : 0;

    const errorRatePercent =
      totalCount > 0 ? Number(((errorCount / totalCount) * 100).toFixed(1)) : 0;

    return {
      totalCount,
      infoCount,
      warnCount,
      errorCount,
      auditCount,
      accessCount,
      avgDurationMs,
      p95DurationMs,
      errorRatePercent,
      requestsLastHour,
      categoryBreakdown,
    };
  }

  public clearLogs(): void {
    this.logs = [];
  }

  public resetToDefault(): void {
    this.initDefaultLogs();
  }

  public subscribe(listener: (log: AppLogEntry) => void): () => void {
    this.listeners.push(listener);
    return () => {
      this.listeners = this.listeners.filter((l) => l !== listener);
    };
  }
}

export const loggerService = new LoggerService();
