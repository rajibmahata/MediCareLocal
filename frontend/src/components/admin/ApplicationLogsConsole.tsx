import React, { useState, useEffect, useRef } from 'react';
import { 
  Activity, 
  Search, 
  RefreshCw, 
  Download, 
  Trash2, 
  ShieldAlert, 
  CheckCircle2, 
  AlertTriangle, 
  Info, 
  SlidersHorizontal, 
  Copy, 
  Check, 
  ChevronDown, 
  ChevronRight, 
  Sparkles, 
  Terminal, 
  Wifi, 
  WifiOff, 
  FileJson, 
  Shield, 
  Clock, 
  Cpu
} from 'lucide-react';
import { AppLogEntry, AppLogLevel, AppLogCategory, AppLogStats } from '../../types';
import { nativeFeedback } from '../../services/nativeFeedback';
import { ConfirmDialog } from '../../shared/components/ConfirmDialog';
import { APP_SLUG } from '../../config';
import { useI18n } from '../../shared/i18n/useI18n';

export const ApplicationLogsConsole: React.FC = () => {
  const { t, format } = useI18n();
  const [logs, setLogs] = useState<AppLogEntry[]>([]);
  const [stats, setStats] = useState<AppLogStats | null>(null);
  const [isLoading, setIsLoading] = useState<boolean>(false);
  const [isLiveStreaming, setIsLiveStreaming] = useState<boolean>(true);
  const [streamInterval, setStreamInterval] = useState<number>(3000); // 3 seconds
  
  // Filters
  const [selectedLevel, setSelectedLevel] = useState<string>('ALL');
  const [selectedCategory, setSelectedCategory] = useState<string>('ALL');
  const [searchQuery, setSearchQuery] = useState<string>('');
  const [limit, setLimit] = useState<number>(100);

  // Expanded log view
  const [expandedLogId, setExpandedLogId] = useState<string | null>(null);
  const [copiedTraceId, setCopiedTraceId] = useState<string | null>(null);
  const [actionNotice, setActionNotice] = useState<string | null>(null);

  const timerRef = useRef<NodeJS.Timeout | null>(null);

  const fetchLogs = async (silent = false) => {
    if (!silent) setIsLoading(true);
    try {
      const params = new URLSearchParams();
      if (selectedLevel !== 'ALL') params.append('level', selectedLevel);
      if (selectedCategory !== 'ALL') params.append('category', selectedCategory);
      if (searchQuery.trim()) params.append('search', searchQuery.trim());
      params.append('limit', String(limit));

      const [logsRes, statsRes] = await Promise.all([
        fetch(`/api/logs?${params.toString()}`),
        fetch('/api/logs/stats'),
      ]);

      if (logsRes.ok) {
        const logsData = await logsRes.json();
        setLogs(logsData.logs || []);
      }
      if (statsRes.ok) {
        const statsData = await statsRes.json();
        setStats(statsData.stats || null);
      }
    } catch {
      // Ignore poll error
    } finally {
      if (!silent) setIsLoading(false);
    }
  };

  useEffect(() => {
    fetchLogs();
  }, [selectedLevel, selectedCategory, searchQuery, limit]);

  useEffect(() => {
    if (!isLiveStreaming) {
      if (timerRef.current) clearInterval(timerRef.current);
      return;
    }

    timerRef.current = setInterval(() => {
      fetchLogs(true);
    }, streamInterval);

    return () => {
      if (timerRef.current) clearInterval(timerRef.current);
    };
  }, [isLiveStreaming, streamInterval, selectedLevel, selectedCategory, searchQuery, limit]);

  const handleCopyTrace = (traceId: string, e: React.MouseEvent) => {
    e.stopPropagation();
    nativeFeedback.tap();
    navigator.clipboard.writeText(traceId);
    setCopiedTraceId(traceId);
    setTimeout(() => setCopiedTraceId(null), 2000);
  };

  const [isClearing, setIsClearing] = useState(false);

  const handleClearLogs = async () => {
    setIsClearing(false);
    nativeFeedback.tap();
    try {
      const res = await fetch('/api/logs', { method: 'DELETE' });
      if (res.ok) {
        setLogs([]);
        setActionNotice(t('admin.logs.cleared'));
        setTimeout(() => setActionNotice(null), 3000);
        fetchLogs(true);
      }
    } catch {
      setActionNotice(t('admin.logs.clearFailed'));
    }
  };

  const handleSimulateLog = async (type: 'error' | 'audit' | 'auth' | 'booking') => {
    nativeFeedback.tap();
    try {
      const res = await fetch('/api/logs/simulate', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ type }),
      });
      if (res.ok) {
        setActionNotice(t('admin.logs.sampleAdded', { type }));
        setTimeout(() => setActionNotice(null), 2500);
        fetchLogs(true);
      }
    } catch {
      // Error
    }
  };

  const handleExportJSON = () => {
    nativeFeedback.tap();
    const dataStr = 'data:text/json;charset=utf-8,' + encodeURIComponent(JSON.stringify(logs, null, 2));
    const downloadAnchor = document.createElement('a');
    downloadAnchor.setAttribute('href', dataStr);
    downloadAnchor.setAttribute('download', `${APP_SLUG}-logs-${Date.now()}.json`);
    document.body.appendChild(downloadAnchor);
    downloadAnchor.click();
    downloadAnchor.remove();
  };

  const getLevelBadgeClass = (level: AppLogLevel) => {
    switch (level) {
      case 'ERROR':
        return 'bg-rose-100 text-rose-800 border-rose-200';
      case 'WARN':
        return 'bg-amber-100 text-amber-800 border-amber-200';
      case 'AUDIT':
        return 'bg-purple-100 text-purple-800 border-purple-200';
      case 'ACCESS':
        return 'bg-sky-100 text-sky-800 border-sky-200';
      case 'DEBUG':
        return 'bg-slate-100 text-slate-700 border-slate-200';
      case 'INFO':
      default:
        return 'bg-emerald-100 text-emerald-800 border-emerald-200';
    }
  };

  const getCategoryColor = (cat: AppLogCategory) => {
    switch (cat) {
      case 'AUTH':
        return 'text-indigo-800 bg-indigo-50 border-indigo-200';
      case 'BOOKING':
        return 'text-teal-800 bg-teal-50 border-teal-200';
      case 'DPDP_PRIVACY':
        return 'text-purple-800 bg-purple-50 border-purple-200';
      case 'CLINICAL':
        return 'text-rose-800 bg-rose-50 border-rose-200';
      case 'SECURITY':
        return 'text-amber-800 bg-amber-50 border-amber-200';
      case 'HTTP':
        return 'text-sky-800 bg-sky-50 border-sky-200';
      case 'SYSTEM':
      default:
        return 'text-slate-600 bg-slate-50 border-slate-200';
    }
  };

  return (
    <div id="application-logs-console" className="space-y-6">
      {/* Top Banner / Realtime Telemetry Header */}
      <div className="bg-slate-900 text-white rounded-2xl p-5 shadow-sm border border-slate-800">
        <div className="flex flex-col md:flex-row md:items-center justify-between gap-4">
          <div>
            <div className="flex items-center gap-2 mb-1.5">
              <span className="bg-sky-500/20 text-sky-400 font-mono text-xs px-2.5 py-0.5 rounded-full border border-sky-500/30 flex items-center gap-1.5">
                <Activity className="w-3.5 h-3.5" />
                {t('admin.logs.badge')}
              </span>
              <span
                className={`font-mono text-xs px-2.5 py-0.5 rounded-full border flex items-center gap-1.5 transition ${
                  isLiveStreaming
                    ? 'bg-emerald-500/20 text-emerald-400 border-emerald-500/30'
                    : 'bg-slate-800 text-slate-400 border-slate-700'
                }`}
              >
                {isLiveStreaming ? (
                  <>
                    <span className="w-2 h-2 rounded-full bg-emerald-400 animate-ping inline-block" />
                    {t('admin.logs.polling', { count: format.number(streamInterval / 1000) })}
                  </>
                ) : (
                  <>
                    <WifiOff className="w-3 h-3 text-slate-400" />
                    {t('admin.logs.paused')}
                  </>
                )}
              </span>
            </div>
            <h2 className="text-xl font-bold tracking-tight">{t('admin.logs.title')}</h2>
            <p className="text-slate-400 text-xs mt-1">
              {t('admin.logs.about')}
            </p>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            <button
              id="btn-toggle-live-stream"
              onClick={() => {
                nativeFeedback.tap();
                setIsLiveStreaming(!isLiveStreaming);
              }}
              className={`px-3 py-1.5 text-xs font-semibold rounded-xl flex items-center gap-1.5 transition ${
                isLiveStreaming
                  ? 'bg-amber-600/80 hover:bg-amber-600 text-white'
                  : 'bg-emerald-600 hover:bg-emerald-500 text-white'
              }`}
            >
              {isLiveStreaming ? <WifiOff className="w-3.5 h-3.5" /> : <Wifi className="w-3.5 h-3.5" />}
              {isLiveStreaming ? t('admin.logs.pause') : t('admin.logs.resume')}
            </button>

            <button
              id="btn-refresh-logs-manual"
              onClick={() => fetchLogs()}
              disabled={isLoading}
              className="px-3 py-1.5 text-xs bg-slate-800 hover:bg-slate-700 text-slate-200 rounded-xl flex items-center gap-1.5 border border-slate-700 transition"
              title={t('admin.logs.refresh')}
            >
              <RefreshCw className={`w-3.5 h-3.5 ${isLoading ? 'animate-spin' : ''}`} />
              {t('admin.logs.refresh')}
            </button>

            <button
              id="btn-export-logs"
              onClick={handleExportJSON}
              className="px-3 py-1.5 text-xs bg-slate-800 hover:bg-slate-700 text-slate-200 rounded-xl flex items-center gap-1.5 border border-slate-700 transition"
              title={t('admin.logs.export')}
            >
              <Download className="w-3.5 h-3.5" />
              {t('admin.logs.export')}
            </button>

            <button
              id="btn-clear-logs"
              onClick={() => setIsClearing(true)}
              className="px-3 py-1.5 text-xs bg-rose-950/60 hover:bg-rose-900 text-rose-300 rounded-xl flex items-center gap-1.5 border border-rose-800/60 transition"
              title={t('admin.logs.clearAll')}
            >
              <Trash2 className="w-3.5 h-3.5" />
              {t('common.action.clear')}
            </button>
          </div>
        </div>

        {/* Live Metrics Grid */}
        {stats && (
          <div className="grid grid-cols-2 sm:grid-cols-5 gap-3 mt-4 pt-4 border-t border-slate-800/80">
            <div className="bg-slate-800/60 p-3 rounded-xl border border-slate-700/50">
              <div className="text-slate-400 text-[11px] font-medium flex items-center gap-1">
                <Terminal className="w-3.5 h-3.5 text-sky-400" />
                {t('admin.logs.total')}
              </div>
              <div className="text-white text-base font-bold mt-0.5">{stats.totalCount}</div>
            </div>

            <div className="bg-slate-800/60 p-3 rounded-xl border border-slate-700/50">
              <div className="text-slate-400 text-[11px] font-medium flex items-center gap-1">
                <Clock className="w-3.5 h-3.5 text-emerald-400" />
                {t('admin.logs.latency')}
              </div>
              <div className="text-emerald-400 text-base font-bold mt-0.5">
                {t('admin.logs.ms', { count: format.number(stats.avgDurationMs) })} <span className="text-[10px] text-slate-400 font-normal">{t('admin.logs.p95', { count: format.number(stats.p95DurationMs) })}</span>
              </div>
            </div>

            <div className="bg-slate-800/60 p-3 rounded-xl border border-slate-700/50">
              <div className="text-slate-400 text-[11px] font-medium flex items-center gap-1">
                <AlertTriangle className="w-3.5 h-3.5 text-rose-400" />
                {t('admin.logs.errorRate')}
              </div>
              <div className={`text-base font-bold mt-0.5 ${stats.errorCount > 0 ? 'text-rose-400' : 'text-emerald-400'}`}>
                {stats.errorRatePercent}% <span className="text-[10px] text-slate-400 font-normal">{t('admin.logs.errorCount', { count: format.number(stats.errorCount) })}</span>
              </div>
            </div>

            <div className="bg-slate-800/60 p-3 rounded-xl border border-slate-700/50">
              <div className="text-slate-400 text-[11px] font-medium flex items-center gap-1">
                <Shield className="w-3.5 h-3.5 text-purple-400" />
                {t('admin.logs.auditEvents')}
              </div>
              <div className="text-purple-300 text-base font-bold mt-0.5">{stats.auditCount}</div>
            </div>

            <div className="bg-slate-800/60 p-3 rounded-xl border border-slate-700/50 col-span-2 sm:col-span-1">
              <div className="text-slate-400 text-[11px] font-medium flex items-center gap-1">
                <Cpu className="w-3.5 h-3.5 text-amber-400" />
                {t('admin.logs.warnings')}
              </div>
              <div className="text-amber-300 text-base font-bold mt-0.5">{stats.warnCount}</div>
            </div>
          </div>
        )}
      </div>

      {actionNotice && (
        <div className="bg-emerald-50 border border-emerald-200 p-3.5 rounded-xl text-xs text-emerald-800 flex items-center gap-2 shadow-xs">
          <CheckCircle2 className="w-4 h-4 text-emerald-600 flex-shrink-0" />
          <span className="font-semibold">{actionNotice}</span>
        </div>
      )}

      {/* Simulator Quick Action Toolbar */}
      <div className="bg-slate-50 border border-slate-200 rounded-2xl p-3.5 flex flex-col sm:flex-row sm:items-center justify-between gap-3 text-xs">
        <div className="flex items-center gap-2 text-slate-700 font-bold">
          <Sparkles className="w-4 h-4 text-sky-600" />
          <span>{t('admin.logs.samples')}</span>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <button
            onClick={() => handleSimulateLog('booking')}
            className="px-2.5 py-1 bg-white hover:bg-slate-100 text-teal-800 border border-teal-200 rounded-lg font-medium transition"
          >
            {t('admin.logs.sampleBooking')}
          </button>
          <button
            onClick={() => handleSimulateLog('auth')}
            className="px-2.5 py-1 bg-white hover:bg-slate-100 text-amber-800 border border-amber-200 rounded-lg font-medium transition"
          >
            {t('admin.logs.sampleAuth')}
          </button>
          <button
            onClick={() => handleSimulateLog('audit')}
            className="px-2.5 py-1 bg-white hover:bg-slate-100 text-purple-800 border border-purple-200 rounded-lg font-medium transition"
          >
            {t('admin.logs.sampleAudit')}
          </button>
          <button
            onClick={() => handleSimulateLog('error')}
            className="px-2.5 py-1 bg-white hover:bg-slate-100 text-rose-800 border border-rose-200 rounded-lg font-medium transition"
          >
            {t('admin.logs.sampleError')}
          </button>
        </div>
      </div>

      {/* Filter & Search Bar */}
      <div className="bg-white rounded-2xl border border-slate-200 p-4 shadow-xs space-y-3">
        <div className="grid grid-cols-1 sm:grid-cols-12 gap-3">
          {/* Search Box */}
          <div className="sm:col-span-5 relative">
            <Search className="w-4 h-4 text-slate-600 absolute left-3 top-1/2 -translate-y-1/2" />
            <input
              id="input-log-search"
              type="text"
              placeholder={t('admin.logs.search')}
              value={searchQuery}
              onChange={(e) => setSearchQuery(e.target.value)}
              className="w-full pl-9 pr-3 py-2 text-xs bg-slate-50 border border-slate-200 rounded-xl focus:bg-white focus:outline-none focus:ring-2 focus:ring-sky-500"
            />
          </div>

          {/* Log Level Filter */}
          <div className="sm:col-span-3">
            <select
              id="select-log-level"
              aria-label={t('admin.logs.levelLabel')}
              value={selectedLevel}
              onChange={(e) => setSelectedLevel(e.target.value)}
              className="w-full py-2 px-3 text-xs bg-slate-50 border border-slate-200 rounded-xl focus:bg-white focus:outline-none focus:ring-2 focus:ring-sky-500 font-medium"
            >
              <option value="ALL">{t('admin.logs.allLevels', { count: format.number(stats?.totalCount ?? 0) })}</option>
              <option value="INFO">{t('admin.logs.levelInfo', { count: format.number(stats?.infoCount ?? 0) })}</option>
              <option value="ACCESS">{t('admin.logs.levelAccess', { count: format.number(stats?.accessCount ?? 0) })}</option>
              <option value="AUDIT">{t('admin.logs.levelAudit', { count: format.number(stats?.auditCount ?? 0) })}</option>
              <option value="WARN">{t('admin.logs.levelWarn', { count: format.number(stats?.warnCount ?? 0) })}</option>
              <option value="ERROR">{t('admin.logs.levelError', { count: format.number(stats?.errorCount ?? 0) })}</option>
            </select>
          </div>

          {/* Category Filter */}
          <div className="sm:col-span-2">
            <select
              id="select-log-category"
              aria-label={t('admin.logs.categoryLabel')}
              value={selectedCategory}
              onChange={(e) => setSelectedCategory(e.target.value)}
              className="w-full py-2 px-3 text-xs bg-slate-50 border border-slate-200 rounded-xl focus:bg-white focus:outline-none focus:ring-2 focus:ring-sky-500 font-medium"
            >
              <option value="ALL">{t('admin.logs.allCategories')}</option>
              <option value="HTTP">{t('admin.logs.catHttp')}</option>
              <option value="AUTH">{t('admin.logs.catAuth')}</option>
              <option value="BOOKING">{t('admin.logs.catBooking')}</option>
              <option value="CLINICAL">{t('admin.logs.catClinical')}</option>
              <option value="DPDP_PRIVACY">{t('admin.logs.catPrivacy')}</option>
              <option value="SECURITY">{t('admin.logs.catSecurity')}</option>
              <option value="SYSTEM">{t('admin.logs.catSystem')}</option>
              <option value="CLIENT">{t('admin.logs.catClient')}</option>
            </select>
          </div>

          {/* Limit selector */}
          <div className="sm:col-span-2">
            <select
              id="select-log-limit"
              aria-label={t('admin.logs.limitLabel')}
              value={limit}
              onChange={(e) => setLimit(Number(e.target.value))}
              className="w-full py-2 px-3 text-xs bg-slate-50 border border-slate-200 rounded-xl focus:bg-white focus:outline-none focus:ring-2 focus:ring-sky-500 font-medium"
            >
              <option value={50}>{t('admin.logs.last', { count: format.number(50) })}</option>
              <option value={100}>{t('admin.logs.last', { count: format.number(100) })}</option>
              <option value={250}>{t('admin.logs.last', { count: format.number(250) })}</option>
              <option value={500}>{t('admin.logs.last', { count: format.number(500) })}</option>
            </select>
          </div>
        </div>
      </div>

      {/* Main Logs Table / Stream List */}
      <div className="bg-white rounded-2xl border border-slate-200 shadow-xs overflow-hidden">
        <div className="p-4 border-b border-slate-200 bg-slate-50/70 flex items-center justify-between">
          <div className="flex items-center gap-2">
            <SlidersHorizontal className="w-4 h-4 text-slate-600" />
            <span className="text-xs font-bold text-slate-700">
              {t('admin.logs.shown', { count: format.number(logs.length) })}
            </span>
          </div>
          <span className="text-[11px] text-slate-600 font-mono">
            {t('admin.logs.newestFirst')}
          </span>
        </div>

        {logs.length === 0 ? (
          <div className="p-12 text-center text-slate-600 space-y-2">
            <Terminal className="w-8 h-8 mx-auto text-slate-300" />
            <p className="text-sm font-semibold text-slate-600">{t('admin.logs.empty')}</p>
            <p className="text-xs">{t('admin.logs.emptyHelp')}</p>
          </div>
        ) : (
          <div className="divide-y divide-slate-100 font-mono text-xs">
            {logs.map((log) => {
              const isExpanded = expandedLogId === log.id;
              const hasMetadata = log.metadata && Object.keys(log.metadata).length > 0;
              const hasStack = Boolean(log.stackTrace);

              return (
                <div
                  key={log.id}
                  className={`transition hover:bg-slate-50/90 cursor-pointer ${
                    isExpanded ? 'bg-sky-50/40' : ''
                  }`}
                  onClick={() => setExpandedLogId(isExpanded ? null : log.id)}
                >
                  <div className="p-3.5 flex flex-col md:flex-row md:items-center justify-between gap-2.5">
                    {/* Left: Level, Category, Message */}
                    <div className="flex items-start md:items-center gap-2.5 flex-1 min-w-0">
                      <button
                        type="button"
                        aria-label={t('common.action.showDetails')}
                        aria-expanded={isExpanded}
                        className="text-slate-600 hover:text-slate-800 mt-0.5 md:mt-0"
                      >
                        {isExpanded ? (
                          <ChevronDown className="w-4 h-4 text-sky-600" />
                        ) : (
                          <ChevronRight className="w-4 h-4" />
                        )}
                      </button>

                      {/* Level Badge */}
                      <span
                        className={`text-[10px] font-bold px-2 py-0.5 rounded border shrink-0 ${getLevelBadgeClass(
                          log.level
                        )}`}
                      >
                        {log.level}
                      </span>

                      {/* Category Badge */}
                      <span
                        className={`text-[10px] font-bold px-1.5 py-0.5 rounded border shrink-0 ${getCategoryColor(
                          log.category
                        )}`}
                      >
                        {log.category}
                      </span>

                      {/* Method + Status */}
                      {log.method && (
                        <span className="text-[11px] font-bold text-slate-800 shrink-0">
                          {log.method}
                        </span>
                      )}
                      {log.statusCode && (
                        <span
                          className={`text-[10px] font-bold px-1.5 py-0.5 rounded shrink-0 ${
                            log.statusCode >= 500
                              ? 'bg-rose-100 text-rose-800'
                              : log.statusCode >= 400
                              ? 'bg-amber-100 text-amber-800'
                              : 'bg-emerald-100 text-emerald-800'
                          }`}
                        >
                          {log.statusCode}
                        </span>
                      )}

                      {/* Duration */}
                      {typeof log.durationMs === 'number' && (
                        <span className="text-[10px] text-slate-600 shrink-0">
                          {t('admin.logs.ms', { count: format.number(log.durationMs) })}
                        </span>
                      )}

                      {/* Message */}
                      <span className="text-slate-800 truncate font-sans text-xs flex-1">
                        {log.message}
                      </span>
                    </div>

                    {/* Right: Timestamp & Trace ID */}
                    <div className="flex items-center gap-2 shrink-0 text-[11px] text-slate-600 pl-6 md:pl-0">
                      <button
                        onClick={(e) => handleCopyTrace(log.traceId, e)}
                        className="px-1.5 py-0.5 bg-slate-100 hover:bg-slate-200 text-slate-600 rounded text-[10px] flex items-center gap-1 border border-slate-200 transition"
                        title={t('admin.logs.copyTrace')}
                      >
                        {copiedTraceId === log.traceId ? (
                          <Check className="w-3 h-3 text-emerald-600" />
                        ) : (
                          <Copy className="w-3 h-3" />
                        )}
                        {log.traceId}
                      </button>

                      <span className="text-slate-600">
                        {format.clock(log.timestamp)}
                      </span>
                    </div>
                  </div>

                  {/* Expanded Detail Panel */}
                  {isExpanded && (
                    <div className="px-4 pb-4 pt-1 bg-slate-900 text-slate-200 rounded-b-xl mx-2 mb-2 p-3 space-y-2.5 text-xs shadow-inner">
                      <div className="grid grid-cols-1 sm:grid-cols-2 md:grid-cols-4 gap-2 text-[11px] border-b border-slate-800 pb-2">
                        <div>
                          <span className="text-slate-400">{t('admin.logs.source')} </span>
                          <span className="text-sky-300 font-bold">{log.source}</span>
                        </div>
                        <div>
                          <span className="text-slate-400">{t('admin.logs.ip')} </span>
                          <span className="text-slate-200">{log.ip || '127.0.0.1'}</span>
                        </div>
                        <div>
                          <span className="text-slate-400">{t('admin.logs.actor')} </span>
                          <span className="text-slate-200">{log.actorId || log.actorType || t('admin.logs.anonymous')}</span>
                        </div>
                        <div>
                          <span className="text-slate-400">{t('admin.logs.time')} </span>
                          <span className="text-slate-300">{log.timestamp}</span>
                        </div>
                      </div>

                      {log.url && (
                        <div className="text-[11px]">
                          <span className="text-slate-400">{t('admin.logs.url')} </span>
                          <span className="text-sky-400 font-semibold">{log.url}</span>
                        </div>
                      )}

                      {log.userAgent && (
                        <div className="text-[11px] truncate">
                          <span className="text-slate-400">{t('admin.logs.userAgent')} </span>
                          <span className="text-slate-300">{log.userAgent}</span>
                        </div>
                      )}

                      {hasMetadata && (
                        <div>
                          <div className="text-[11px] font-bold text-sky-400 mb-1 flex items-center gap-1">
                            <FileJson className="w-3.5 h-3.5" />
                            {t('admin.logs.metadata')}
                          </div>
                          <pre className="bg-slate-950 p-2 rounded-lg border border-slate-800 text-[11px] overflow-x-auto text-emerald-400">
                            {JSON.stringify(log.metadata, null, 2)}
                          </pre>
                        </div>
                      )}

                      {hasStack && (
                        <div>
                          <div className="text-[11px] font-bold text-rose-400 mb-1 flex items-center gap-1">
                            <ShieldAlert className="w-3.5 h-3.5" />
                            {t('admin.logs.stack')}
                          </div>
                          <pre className="bg-rose-950/40 p-2 rounded-lg border border-rose-900/60 text-[11px] overflow-x-auto text-rose-300 font-mono whitespace-pre-wrap">
                            {log.stackTrace}
                          </pre>
                        </div>
                      )}
                    </div>
                  )}
                </div>
              );
            })}
          </div>
        )}
      </div>

      {isClearing && (
        <ConfirmDialog
          isDanger
          title={t('admin.logs.clearTitle')}
          text={t('admin.logs.clearText')}
          confirmLabel={t('admin.logs.clearAll')}
          onConfirm={handleClearLogs}
          onCancel={() => setIsClearing(false)}
        />
      )}
    </div>
  );
};
