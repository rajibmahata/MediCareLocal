import React, { useState, useEffect } from 'react';
import { 
  CheckCircle2, 
  XCircle, 
  Terminal, 
  FileCode2, 
  ExternalLink, 
  Play, 
  Copy, 
  Check, 
  ShieldCheck, 
  RefreshCw,
  Braces,
  ListFilter
} from 'lucide-react';
import { APP_NAME } from '../../config';
import { nativeFeedback } from '../../services/nativeFeedback';
import type { MessageKey } from '../../shared/i18n/languages';
import { useI18n } from '../../shared/i18n/useI18n';

interface ValidationIssue {
  field: string;
  message: string;
  code?: string;
}

interface ValidationReport {
  valid: boolean;
  endpoint: string;
  method: string;
  validatedData?: any;
  errors?: ValidationIssue[];
  timestamp?: string;
}

interface SpecValidationReport {
  success: boolean;
  valid: boolean;
  pathCount: number;
  operationCount: number;
  schemaCount: number;
  issues: string[];
  timestamp?: string;
}

interface Preset {
  name: MessageKey;
  endpoint: string;
  method: 'POST' | 'PATCH';
  description: MessageKey;
  payload: any;
  shouldFail?: boolean;
}

const PRESETS: Preset[] = [
  {
    name: 'admin.api.otpValid',
    endpoint: '/api/auth/otp/request',
    method: 'POST',
    description: 'admin.api.otpValidAbout',
    payload: { phone: '0000000001' },
  },
  {
    name: 'admin.api.otpInvalid',
    shouldFail: true,
    endpoint: '/api/auth/otp/request',
    method: 'POST',
    description: 'admin.api.otpInvalidAbout',
    payload: { phone: '12345' },
  },
  {
    name: 'admin.api.doctorValid',
    endpoint: '/api/auth/doctor/register',
    method: 'POST',
    description: 'admin.api.doctorValidAbout',
    payload: {
      name: 'Dr. Asha Demo',
      phone: '0000000201',
      specialty: 'Cardiology',
      registrationNumber: 'DEMO-88741',
      stateMedicalCouncil: 'West Bengal Medical Council',
      experienceYears: 14,
      consultationFee: 600,
      clinicId: 'c1',
      qualifications: ['MBBS', 'MD (Cardiology)'],
      languages: ['English', 'Bengali', 'Hindi'],
      about: 'Senior Cardiologist specializing in preventive heart health.',
    },
  },
  {
    name: 'admin.api.doctorFee',
    shouldFail: true,
    endpoint: '/api/auth/doctor/register',
    method: 'POST',
    description: 'admin.api.doctorFeeAbout',
    payload: {
      name: 'Dr. Asha Demo',
      phone: '0000000201',
      specialty: 'Cardiology',
      registrationNumber: 'DEMO-88741',
      stateMedicalCouncil: 'West Bengal Medical Council',
      experienceYears: 14,
      consultationFee: 999999,
      clinicId: 'c1',
      qualifications: ['MBBS'],
      languages: ['English'],
    },
  },
  {
    name: 'admin.api.bookingValid',
    endpoint: '/api/bookings',
    method: 'POST',
    description: 'admin.api.bookingValidAbout',
    payload: {
      slotId: 's101',
      holdToken: 'hold_99a8b7c6d5',
      patientName: 'Demo Patient One',
      patientPhone: '0000000001',
      dpdpConsentAccepted: true,
    },
  },
  {
    name: 'admin.api.bookingNoConsent',
    shouldFail: true,
    endpoint: '/api/bookings',
    method: 'POST',
    description: 'admin.api.bookingNoConsentAbout',
    payload: {
      slotId: 's101',
      holdToken: 'hold_99a8b7c6d5',
      patientName: 'Demo Patient One',
      patientPhone: '0000000001',
      dpdpConsentAccepted: false,
    },
  },
  {
    name: 'admin.api.reviewInvalid',
    shouldFail: true,
    endpoint: '/api/reviews',
    method: 'POST',
    description: 'admin.api.reviewInvalidAbout',
    payload: {
      doctorId: 'doc-1',
      patientName: 'Demo Patient One',
      patientPhone: '0000000001',
      rating: 7.5,
      text: 'Good doctor',
    },
  },
];

export const ApiSwaggerConsole: React.FC = () => {
  const { t, format } = useI18n();
  const [selectedPreset, setSelectedPreset] = useState<Preset>(PRESETS[0]);
  const [endpoint, setEndpoint] = useState<string>(PRESETS[0].endpoint);
  const [method, setMethod] = useState<'POST' | 'PATCH'>(PRESETS[0].method);
  const [jsonPayload, setJsonPayload] = useState<string>(JSON.stringify(PRESETS[0].payload, null, 2));
  
  const [specValidation, setSpecValidation] = useState<SpecValidationReport | null>(null);
  const [isLoadingSpec, setIsLoadingSpec] = useState<boolean>(false);
  const [validationResult, setValidationResult] = useState<ValidationReport | null>(null);
  const [isValidating, setIsValidating] = useState<boolean>(false);
  const [copiedCurl, setCopiedCurl] = useState<boolean>(false);

  useEffect(() => {
    fetchSpecValidation();
  }, []);

  const fetchSpecValidation = async () => {
    setIsLoadingSpec(true);
    try {
      const res = await fetch('/api/docs/spec-validation');
      if (res.ok) {
        const data = await res.json();
        setSpecValidation(data);
      }
    } catch {
      // Fallback
    } finally {
      setIsLoadingSpec(false);
    }
  };

  const handleSelectPreset = (preset: Preset) => {
    setSelectedPreset(preset);
    setEndpoint(preset.endpoint);
    setMethod(preset.method);
    setJsonPayload(JSON.stringify(preset.payload, null, 2));
    setValidationResult(null);
    nativeFeedback.tap();
  };

  const handleRunValidation = async () => {
    nativeFeedback.tap();
    setIsValidating(true);
    try {
      let parsed = {};
      try {
        parsed = JSON.parse(jsonPayload);
      } catch {
        setValidationResult({
          valid: false,
          endpoint,
          method,
          errors: [{ field: t('admin.api.body'), message: t('admin.api.badJson') }],
        });
        setIsValidating(false);
        return;
      }

      const res = await fetch('/api/docs/validate', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          endpoint,
          method,
          payload: parsed,
        }),
      });

      const data = await res.json();
      setValidationResult(data);
    } catch {
      setValidationResult({
        valid: false,
        endpoint,
        method,
        errors: [{ field: t('admin.api.network'), message: t('admin.api.noAnswer') }],
      });
    } finally {
      setIsValidating(false);
    }
  };

  const handleCopyCurl = () => {
    nativeFeedback.tap();
    const curl = `curl -X ${method} "${window.location.origin}${endpoint}" \\
  -H "Content-Type: application/json" \\
  -d '${jsonPayload.replace(/'/g, "'\\''")}'`;
    navigator.clipboard.writeText(curl);
    setCopiedCurl(true);
    setTimeout(() => setCopiedCurl(false), 2000);
  };

  return (
    <div id="swagger-validation-console" className="space-y-6">
      {/* Top Banner / Swagger Specification Integrity */}
      <div className="bg-slate-900 text-white rounded-2xl p-5 shadow-sm border border-slate-800">
        <div className="flex flex-col md:flex-row md:items-center justify-between gap-4">
          <div>
            <div className="flex items-center gap-2 mb-1">
              <span className="bg-sky-500/20 text-sky-400 font-mono text-xs px-2.5 py-0.5 rounded-full border border-sky-500/30 flex items-center gap-1.5">
                <FileCode2 className="w-3.5 h-3.5" />
                {t('admin.api.spec')}
              </span>
              <span className="bg-emerald-500/20 text-emerald-400 font-mono text-xs px-2.5 py-0.5 rounded-full border border-emerald-500/30 flex items-center gap-1.5">
                <ShieldCheck className="w-3.5 h-3.5" />
                {t('admin.api.badge')}
              </span>
            </div>
            <h2 className="text-xl font-bold tracking-tight">{t('admin.api.title')}</h2>
            <p className="text-slate-400 text-xs mt-1">
              {t('admin.api.about')}
            </p>
          </div>

          <div className="flex items-center gap-3">
            <button
              id="btn-refresh-spec"
              onClick={fetchSpecValidation}
              disabled={isLoadingSpec}
              className="px-3 py-2 text-xs bg-slate-800 hover:bg-slate-700 text-slate-300 rounded-lg flex items-center gap-1.5 border border-slate-700 transition"
              title={t('admin.api.verify')}
            >
              <RefreshCw className={`w-3.5 h-3.5 ${isLoadingSpec ? 'animate-spin' : ''}`} />
              {t('admin.api.verify')}
            </button>
            <a
              id="btn-open-swagger-ui"
              href="/api/docs"
              target="_blank"
              rel="noopener noreferrer"
              className="px-4 py-2 text-xs font-semibold bg-sky-700 hover:bg-sky-800 text-white rounded-lg flex items-center gap-1.5 shadow-sm transition"
            >
              <ExternalLink className="w-3.5 h-3.5" />
              {t('admin.api.open')}
            </a>
          </div>
        </div>

        {/* Spec Integrity Stats */}
        {specValidation && (
          <div className="grid grid-cols-2 sm:grid-cols-4 gap-3 mt-4 pt-4 border-t border-slate-800/80">
            <div className="bg-slate-800/60 p-3 rounded-xl border border-slate-700/50">
              <div className="text-slate-400 text-[11px] font-medium">{t('admin.api.status')}</div>
              <div className="text-emerald-400 text-sm font-semibold flex items-center gap-1.5 mt-0.5">
                <CheckCircle2 className="w-4 h-4 text-emerald-400" />
                {specValidation.valid ? t('admin.api.valid') : t('admin.api.invalid')}
              </div>
            </div>
            <div className="bg-slate-800/60 p-3 rounded-xl border border-slate-700/50">
              <div className="text-slate-400 text-[11px] font-medium">{t('admin.api.paths')}</div>
              <div className="text-slate-100 text-sm font-semibold mt-0.5">{format.number(specValidation.pathCount)}</div>
            </div>
            <div className="bg-slate-800/60 p-3 rounded-xl border border-slate-700/50">
              <div className="text-slate-400 text-[11px] font-medium">{t('admin.api.operations')}</div>
              <div className="text-slate-100 text-sm font-semibold mt-0.5">{format.number(specValidation.operationCount)}</div>
            </div>
            <div className="bg-slate-800/60 p-3 rounded-xl border border-slate-700/50">
              <div className="text-slate-400 text-[11px] font-medium">{t('admin.api.schemas')}</div>
              <div className="text-slate-100 text-sm font-semibold mt-0.5">{format.number(specValidation.schemaCount)}</div>
            </div>
          </div>
        )}
      </div>

      {/* Main Validation Test Lab */}
      <div className="grid grid-cols-1 lg:grid-cols-12 gap-6">
        {/* Left Column: Preset Test Payloads */}
        <div className="lg:col-span-4 space-y-3">
          <div className="flex items-center justify-between">
            <h3 className="text-sm font-bold text-slate-800 flex items-center gap-1.5">
              <ListFilter className="w-4 h-4 text-sky-600" />
              {t('admin.api.cases')}
            </h3>
            <span className="text-[11px] text-slate-600 font-medium">{t('admin.api.caseCount', { count: format.number(PRESETS.length) })}</span>
          </div>

          <div className="space-y-2 max-h-[540px] overflow-y-auto pr-1">
            {PRESETS.map((preset, idx) => {
              const isSelected = selectedPreset.name === preset.name;
              const isErrorTrigger = preset.shouldFail;
              return (
                <button
                  key={idx}
                  onClick={() => handleSelectPreset(preset)}
                  className={`w-full text-left p-3 rounded-xl border transition flex flex-col gap-1.5 ${
                    isSelected
                      ? 'bg-sky-50 border-sky-500 shadow-xs'
                      : 'bg-white hover:bg-slate-50 border-slate-200'
                  }`}
                >
                  <div className="flex items-center justify-between gap-2">
                    <span className="text-xs font-bold text-slate-800 leading-tight">
                      {t(preset.name)}
                    </span>
                    <span
                      className={`text-[10px] font-mono font-bold px-1.5 py-0.5 rounded ${
                        isErrorTrigger
                          ? 'bg-amber-100 text-amber-800'
                          : 'bg-emerald-100 text-emerald-800'
                      }`}
                    >
                      {isErrorTrigger ? t('admin.api.shouldFail') : t('admin.api.shouldPass')}
                    </span>
                  </div>
                  <div className="flex items-center gap-1.5 text-[11px] text-slate-600 font-mono">
                    <span className="text-sky-700 font-bold">{preset.method}</span>
                    <span className="truncate">{preset.endpoint}</span>
                  </div>
                  <p className="text-[11px] text-slate-600 line-clamp-2">{t(preset.description)}</p>
                </button>
              );
            })}
          </div>
        </div>

        {/* Right Column: Live Interactive Runner & Results */}
        <div className="lg:col-span-8 space-y-4">
          <div className="bg-white rounded-2xl border border-slate-200 p-5 shadow-xs">
            <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 mb-4">
              <div className="flex items-center gap-2">
                <span className="px-2.5 py-1 text-xs font-mono font-bold bg-slate-900 text-sky-400 rounded-md">
                  {method}
                </span>
                <span className="font-mono text-sm font-semibold text-slate-800">
                  {endpoint}
                </span>
              </div>

              <div className="flex items-center gap-2">
                <button
                  id="btn-copy-curl"
                  onClick={handleCopyCurl}
                  className="px-3 py-1.5 text-xs font-medium text-slate-600 hover:text-slate-900 bg-slate-100 hover:bg-slate-200 rounded-lg flex items-center gap-1.5 transition"
                >
                  {copiedCurl ? <Check className="w-3.5 h-3.5 text-emerald-600" /> : <Copy className="w-3.5 h-3.5" />}
                  {copiedCurl ? t('admin.api.copied') : t('admin.api.copy')}
                </button>
                <button
                  id="btn-run-validation"
                  onClick={handleRunValidation}
                  disabled={isValidating}
                  className="px-4 py-1.5 text-xs font-bold text-white bg-sky-700 hover:bg-sky-800 active:scale-95 disabled:opacity-50 rounded-lg flex items-center gap-1.5 shadow-sm transition"
                >
                  <Play className={`w-3.5 h-3.5 ${isValidating ? 'animate-spin' : ''}`} />
                  {isValidating ? t('admin.api.checking') : t('admin.api.check')}
                </button>
              </div>
            </div>

            {/* JSON Request Payload Editor */}
            <div className="space-y-1.5">
              <div className="flex items-center justify-between text-xs text-slate-600 font-medium">
                <span className="flex items-center gap-1">
                  <Braces className="w-3.5 h-3.5 text-slate-600" />
                  {t('admin.api.body')}
                </span>
                <span className="text-[11px] text-slate-600">{t('admin.api.editable')}</span>
              </div>
              <textarea
                id="swagger-payload-editor"
                aria-label={t('admin.api.body')}
                value={jsonPayload}
                onChange={(e) => setJsonPayload(e.target.value)}
                rows={9}
                className="w-full font-mono text-xs p-3 bg-slate-900 text-sky-300 rounded-xl border border-slate-800 focus:outline-none focus:ring-2 focus:ring-sky-500 resize-y"
                spellCheck={false}
              />
            </div>

            {/* Validation Output Diagnostic Card */}
            {validationResult && (
              <div
                id="validation-result-card"
                className={`mt-4 p-4 rounded-xl border transition ${
                  validationResult.valid
                    ? 'bg-emerald-50/80 border-emerald-300 text-emerald-950'
                    : 'bg-rose-50/80 border-rose-300 text-rose-950'
                }`}
              >
                <div className="flex items-start justify-between gap-2">
                  <div className="flex items-center gap-2">
                    {validationResult.valid ? (
                      <CheckCircle2 className="w-5 h-5 text-emerald-600 flex-shrink-0" />
                    ) : (
                      <XCircle className="w-5 h-5 text-rose-600 flex-shrink-0" />
                    )}
                    <div>
                      <h4 className="font-bold text-sm">
                        {validationResult.valid
                          ? t('admin.api.passed')
                          : t('admin.api.failed')}
                      </h4>
                      <p className="text-xs opacity-80">
                        {validationResult.valid
                          ? t('admin.api.passedAbout')
                          : t('admin.api.failedAbout', { count: format.number(validationResult.errors?.length || 1) })}
                      </p>
                    </div>
                  </div>
                  <span className="text-[10px] font-mono opacity-70">
                    {validationResult.timestamp ? format.clock(validationResult.timestamp) : ''}
                  </span>
                </div>

                {/* Field-level error diagnostics */}
                {validationResult.errors && validationResult.errors.length > 0 && (
                  <div className="mt-3 space-y-1.5 border-t border-rose-200 pt-3">
                    <div className="text-xs font-semibold text-rose-900">{t('admin.api.problems')}</div>
                    <div className="space-y-1">
                      {validationResult.errors.map((err, i) => (
                        <div key={i} className="flex items-start gap-2 text-xs bg-white/70 p-2 rounded-lg border border-rose-200">
                          <span className="font-mono font-bold text-rose-700 bg-rose-100 px-1.5 py-0.5 rounded text-[11px]">
                            {err.field}
                          </span>
                          <span className="text-rose-900 leading-snug">{err.message}</span>
                        </div>
                      ))}
                    </div>
                  </div>
                )}

                {/* Validated sanitized output */}
                {validationResult.valid && validationResult.validatedData && (
                  <div className="mt-3 border-t border-emerald-200 pt-3">
                    <div className="text-xs font-semibold text-emerald-900 mb-1">{t('admin.api.result')}</div>
                    <pre className="text-[11px] font-mono bg-white/80 p-2.5 rounded-lg border border-emerald-200 text-emerald-950 overflow-x-auto">
                      {JSON.stringify(validationResult.validatedData, null, 2)}
                    </pre>
                  </div>
                )}
              </div>
            )}
          </div>

          {/* Quick cURL / Developer Documentation Guide */}
          <div className="bg-slate-50 border border-slate-200 rounded-xl p-4 text-xs text-slate-600 space-y-2">
            <div className="font-bold text-slate-800 flex items-center gap-1.5">
              <Terminal className="w-4 h-4 text-sky-600" />
              {t('admin.api.guide')}
            </div>
            <p>
              {t('admin.api.guideDocs', { app: APP_NAME })}{' '}
              <a href="/api/docs" target="_blank" rel="noopener noreferrer" className="font-mono text-sky-800 underline font-semibold">
                /api/docs
              </a>{' '}
              {t('admin.api.guideSpec')}{' '}
              <a href="/api/docs/spec.json" target="_blank" rel="noopener noreferrer" className="font-mono text-sky-800 underline font-semibold">
                /api/docs/spec.json
              </a>.
            </p>
          </div>
        </div>
      </div>
    </div>
  );
};
