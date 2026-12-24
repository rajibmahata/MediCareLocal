import { Router, Request, Response } from 'express';
import { swaggerSpec } from '../swagger/swaggerSpec';
import * as schemas from '../schemas/validationSchemas';
import { ZodError, ZodSchema } from 'zod';
import swaggerUi from 'swagger-ui-express';

export const docsRouter = Router();

// Mapping of endpoint + method to validation schema
const endpointSchemaMap: Record<string, Record<string, ZodSchema<any>>> = {
  '/api/auth/otp/request': { POST: schemas.OtpRequestSchema },
  '/api/auth/otp/verify': { POST: schemas.OtpVerifySchema },
  '/api/auth/doctor/register': { POST: schemas.DoctorRegisterSchema },
  '/api/auth/doctor/login': { POST: schemas.DoctorLoginSchema },
  '/api/auth/clinic/register': { POST: schemas.ClinicRegisterSchema },
  '/api/auth/admin/mfa-verify': { POST: schemas.AdminMfaVerifySchema },
  '/api/slots/hold': { POST: schemas.HoldSlotSchema },
  '/api/slots/release': { POST: schemas.ReleaseSlotSchema },
  '/api/bookings': { POST: schemas.CreateBookingSchema },
  '/api/bookings/{id}/status': { PATCH: schemas.UpdateBookingStatusSchema },
  '/api/triage/assess': { POST: schemas.TriageAssessmentSchema },
  '/api/privacy/erasure': { POST: schemas.PrivacyErasureSchema },
  '/api/reviews': { POST: schemas.CreateReviewSchema },
  '/api/reviews/{id}/toggle-hide': { PATCH: schemas.ToggleHideReviewSchema },
  '/api/logs/ingest': { POST: schemas.IngestLogSchema },
};

// 1. Raw OpenAPI Spec JSON
docsRouter.get('/spec.json', (req: Request, res: Response) => {
  res.setHeader('Content-Type', 'application/json');
  res.status(200).json(swaggerSpec);
});

// 2. Swagger Spec Integrity Validation
docsRouter.get('/spec-validation', (req: Request, res: Response) => {
  const issues: string[] = [];
  
  if (!swaggerSpec.openapi || !swaggerSpec.openapi.startsWith('3.')) {
    issues.push('Invalid OpenAPI version: expected 3.x');
  }
  if (!swaggerSpec.info || !swaggerSpec.info.title || !swaggerSpec.info.version) {
    issues.push('Missing required info.title or info.version in OpenAPI specification');
  }
  if (!swaggerSpec.paths || Object.keys(swaggerSpec.paths).length === 0) {
    issues.push('OpenAPI specification must define at least one path');
  }

  const pathCount = Object.keys(swaggerSpec.paths || {}).length;
  let operationCount = 0;

  for (const [pathKey, pathItem] of Object.entries(swaggerSpec.paths || {})) {
    for (const [method, op] of Object.entries(pathItem as any)) {
      if (['get', 'post', 'put', 'patch', 'delete'].includes(method.toLowerCase())) {
        operationCount++;
        const operation = op as any;
        if (!operation.responses || Object.keys(operation.responses).length === 0) {
          issues.push(`Endpoint ${method.toUpperCase()} ${pathKey} is missing response definitions`);
        }
        if (!operation.summary) {
          issues.push(`Endpoint ${method.toUpperCase()} ${pathKey} is missing summary`);
        }
      }
    }
  }

  const isValid = issues.length === 0;

  res.status(200).json({
    success: true,
    valid: isValid,
    pathCount,
    operationCount,
    schemaCount: Object.keys(swaggerSpec.components?.schemas || {}).length,
    issues,
    timestamp: new Date().toISOString(),
  });
});

// 3. Live Endpoint Payload Validation Runner
docsRouter.post('/validate', async (req: Request, res: Response): Promise<void> => {
  const { endpoint, method = 'POST', payload } = req.body || {};

  if (!endpoint) {
    res.status(400).json({
      valid: false,
      error: 'Missing endpoint to validate against',
      errors: [{ field: 'endpoint', message: 'Endpoint path is required' }],
    });
    return;
  }

  // Normalize endpoint format
  const normalizedEndpoint = endpoint.trim();
  const normalizedMethod = (method || 'POST').toUpperCase();

  const methodMap = endpointSchemaMap[normalizedEndpoint];
  if (!methodMap || !methodMap[normalizedMethod]) {
    res.status(404).json({
      valid: false,
      error: `No schema validation rules registered for ${normalizedMethod} ${normalizedEndpoint}`,
      supportedEndpoints: Object.keys(endpointSchemaMap),
    });
    return;
  }

  const schema = methodMap[normalizedMethod];

  try {
    const parseResult = await schema.safeParseAsync(payload || {});
    if (parseResult.success) {
      res.status(200).json({
        valid: true,
        endpoint: normalizedEndpoint,
        method: normalizedMethod,
        validatedData: parseResult.data,
        errors: [],
        timestamp: new Date().toISOString(),
      });
      return;
    }

    const issueList = Array.isArray(parseResult.error?.issues)
      ? parseResult.error.issues
      : Array.isArray((parseResult.error as any)?.errors)
      ? (parseResult.error as any).errors
      : [];

    const formattedErrors = issueList.map((e: any) => ({
      field: Array.isArray(e.path) ? e.path.join('.') || 'root' : String(e.path || 'root'),
      message: e.message || 'Validation error',
      code: e.code,
    }));

    res.status(200).json({
      valid: false,
      endpoint: normalizedEndpoint,
      method: normalizedMethod,
      errors: formattedErrors,
      timestamp: new Date().toISOString(),
    });
  } catch (err: any) {
    res.status(500).json({
      valid: false,
      error: 'Internal schema parsing error',
      details: String(err?.message || err),
    });
  }
});

// 4. Mount Interactive Swagger UI
const swaggerUiOptions = {
  customCss: `
    .swagger-ui .topbar { background-color: #0f172a; padding: 12px 0; }
    .swagger-ui .topbar-wrapper .link img { display: none; }
    .swagger-ui .topbar-wrapper .link:after { content: "🏥 MediCareLocal API & Swagger Documentation"; font-weight: 700; color: #38bdf8; font-size: 1.1rem; }
    .swagger-ui .info { margin: 20px 0; }
    .swagger-ui .info .title { color: #0f172a; }
  `,
  customSiteTitle: 'MediCareLocal API Documentation & Validation',
};

docsRouter.use('/', swaggerUi.serve);
docsRouter.get('/', swaggerUi.setup(swaggerSpec, swaggerUiOptions));
