export const swaggerSpec = {
  openapi: '3.0.3',
  info: {
    title: 'MediCareLocal OPD & Healthcare API',
    version: '1.0.0',
    description: `
**MediCareLocal** is an end-to-end Local Clinic OPD Booking & Queue Management Platform engineered in full compliance with the **India Digital Personal Data Protection (DPDP) Act, 2023 / 2025 Rules**.

### Key Capabilities:
- **Zero-Friction Authentication**: OTP mobile sign-in, Medical Council registration checks, 6-digit postal PIN validation, and Admin MFA.
- **OPD Concurrency Engine**: Atomic slot holds with lock mutexes preventing overbooking and race conditions.
- **AI Clinical Triage Assistant**: Symptom assessment, multilingual emergency red-flag identification, and doctor specialty routing.
- **DPDP Act Compliance**: Right to Data Portability (JSON export), Right to Erasure (anonymization/pseudonymization), and immutable compliance audit trails.
- **Transparent Review System**: Mathematical average preservation with transparent 10-hide quota limit for doctors.
    `,
    contact: {
      name: 'MediCareLocal Engineering & Compliance Team',
      email: 'compliance@medicarelocal.in',
      url: 'https://medicarelocal.in',
    },
    license: {
      name: 'Proprietary - Indian Healthcare DPDP Standards',
      url: 'https://www.meity.gov.in/dpdp',
    },
  },
  servers: [
    {
      url: '/',
      description: 'Current Environment Host',
    },
  ],
  tags: [
    { name: 'Health', description: 'System health, uptime diagnostics, and compliance status' },
    { name: 'Authentication', description: 'OTP authentication, doctor/clinic onboarding, and Admin MFA' },
    { name: 'Clinics', description: 'Clinic discovery, area/facility search, and admin verification' },
    { name: 'Doctors', description: 'Doctor directory, specialty filtering, and detailed profile lookup' },
    { name: 'Slots', description: 'Real-time OPD slots, atomic slot holds, and mutex releases' },
    { name: 'Bookings', description: 'OPD booking creation, queue token generation, and status progression' },
    { name: 'Triage', description: 'AI clinical triage and emergency red-flag symptom evaluator' },
    { name: 'Privacy', description: 'India DPDP Act 2025 data portability, user erasure, and audit logs' },
    { name: 'Reviews', description: 'Doctor reviews, patient ratings, and transparent moderation' },
    { name: 'Validation', description: 'Swagger and OpenAPI schema validation utilities' },
  ],
  paths: {
    '/api/health': {
      get: {
        tags: ['Health'],
        summary: 'Check API and system health',
        description: 'Returns operational status, uptime, storage engine, and DPDP Act 2025 compliance posture.',
        responses: {
          '200': {
            description: 'System is fully operational and healthy',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/HealthResponse' },
              },
            },
          },
        },
      },
    },
    '/api/auth/otp/request': {
      post: {
        tags: ['Authentication'],
        summary: 'Request 6-digit OTP for Indian mobile number',
        description: 'Generates and dispatches an OTP for patient authentication with rate-limiting.',
        requestBody: {
          required: true,
          content: {
            'application/json': {
              schema: { $ref: '#/components/schemas/OtpRequest' },
            },
          },
        },
        responses: {
          '200': {
            description: 'OTP dispatched successfully',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/OtpResponse' },
              },
            },
          },
          '400': {
            description: 'Invalid phone number format',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/ErrorResponse' },
              },
            },
          },
        },
      },
    },
    '/api/auth/otp/verify': {
      post: {
        tags: ['Authentication'],
        summary: 'Verify OTP and authenticate patient',
        description: 'Validates 6-digit OTP. Automatically registers new patient accounts.',
        requestBody: {
          required: true,
          content: {
            'application/json': {
              schema: { $ref: '#/components/schemas/OtpVerify' },
            },
          },
        },
        responses: {
          '200': {
            description: 'Patient authenticated successfully',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/AuthSuccessResponse' },
              },
            },
          },
          '400': {
            description: 'Invalid OTP or phone number format',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/ErrorResponse' },
              },
            },
          },
          '401': {
            description: 'Incorrect OTP code provided',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/ErrorResponse' },
              },
            },
          },
        },
      },
    },
    '/api/auth/doctor/register': {
      post: {
        tags: ['Authentication'],
        summary: 'Register and onboard a medical practitioner',
        description: 'Registers doctor with State Medical Council / NMC registration number and consultation fees.',
        requestBody: {
          required: true,
          content: {
            'application/json': {
              schema: { $ref: '#/components/schemas/DoctorRegister' },
            },
          },
        },
        responses: {
          '201': {
            description: 'Doctor profile created and authenticated',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/AuthSuccessResponse' },
              },
            },
          },
          '400': {
            description: 'Validation failure for registration number, phone, or fee limits',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/ErrorResponse' },
              },
            },
          },
        },
      },
    },
    '/api/auth/doctor/login': {
      post: {
        tags: ['Authentication'],
        summary: 'Doctor credential login',
        description: 'Authenticate doctor via verified phone number and registration number.',
        requestBody: {
          required: true,
          content: {
            'application/json': {
              schema: { $ref: '#/components/schemas/DoctorLogin' },
            },
          },
        },
        responses: {
          '200': {
            description: 'Doctor logged in successfully',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/AuthSuccessResponse' },
              },
            },
          },
          '401': {
            description: 'Invalid credentials or unregistered doctor',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/ErrorResponse' },
              },
            },
          },
        },
      },
    },
    '/api/auth/clinic/register': {
      post: {
        tags: ['Authentication'],
        summary: 'Register a local healthcare clinic',
        description: 'Registers clinic with physical address, 6-digit postal PIN code, and facilities. Enters pending approval state.',
        requestBody: {
          required: true,
          content: {
            'application/json': {
              schema: { $ref: '#/components/schemas/ClinicRegister' },
            },
          },
        },
        responses: {
          '201': {
            description: 'Clinic onboarded successfully',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/AuthSuccessResponse' },
              },
            },
          },
          '400': {
            description: 'Invalid PIN code or address validation failure',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/ErrorResponse' },
              },
            },
          },
        },
      },
    },
    '/api/auth/clinic/login': {
      post: {
        tags: ['Authentication'],
        summary: 'Clinic manager login',
        description: 'Authenticate clinic manager via registered phone number.',
        requestBody: {
          required: true,
          content: {
            'application/json': {
              schema: {
                type: 'object',
                required: ['phone'],
                properties: {
                  phone: { type: 'string', example: '9876543212' },
                },
              },
            },
          },
        },
        responses: {
          '200': {
            description: 'Clinic staff authenticated',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/AuthSuccessResponse' },
              },
            },
          },
          '401': {
            description: 'Unregistered clinic phone',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/ErrorResponse' },
              },
            },
          },
        },
      },
    },
    '/api/auth/admin/mfa-verify': {
      post: {
        tags: ['Authentication'],
        summary: 'Admin multi-factor authentication (MFA)',
        description: 'Validates administrative credentials and 6-digit time-based MFA token.',
        requestBody: {
          required: true,
          content: {
            'application/json': {
              schema: { $ref: '#/components/schemas/AdminMfaVerify' },
            },
          },
        },
        responses: {
          '200': {
            description: 'Admin authenticated with root privileges',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/AuthSuccessResponse' },
              },
            },
          },
          '401': {
            description: 'Invalid admin credentials or incorrect MFA token',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/ErrorResponse' },
              },
            },
          },
        },
      },
    },
    '/api/clinics': {
      get: {
        tags: ['Clinics'],
        summary: 'List verified clinics',
        description: 'Retrieve all approved clinics with optional locality/city and facility filters.',
        parameters: [
          { name: 'city', in: 'query', schema: { type: 'string' }, description: 'Filter by city or area name' },
          { name: 'facility', in: 'query', schema: { type: 'string' }, description: 'Filter by facility (e.g. Pharmacy, ECG)' },
          { name: 'includeUnapproved', in: 'query', schema: { type: 'boolean' }, description: 'Include pending clinics (Admin only)' },
        ],
        responses: {
          '200': {
            description: 'List of clinics retrieved',
            content: {
              'application/json': {
                schema: {
                  type: 'object',
                  properties: {
                    success: { type: 'boolean', example: true },
                    count: { type: 'integer', example: 4 },
                    data: {
                      type: 'array',
                      items: { $ref: '#/components/schemas/Clinic' },
                    },
                  },
                },
              },
            },
          },
        },
      },
    },
    '/api/clinics/{id}': {
      get: {
        tags: ['Clinics'],
        summary: 'Get clinic by ID',
        description: 'Retrieve detailed clinic profile, doctors, and facilities.',
        parameters: [
          { name: 'id', in: 'path', required: true, schema: { type: 'string' }, description: 'Clinic identifier' },
        ],
        responses: {
          '200': {
            description: 'Clinic profile found',
            content: {
              'application/json': {
                schema: {
                  type: 'object',
                  properties: {
                    success: { type: 'boolean', example: true },
                    data: { $ref: '#/components/schemas/Clinic' },
                  },
                },
              },
            },
          },
          '404': {
            description: 'Clinic not found',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/ErrorResponse' },
              },
            },
          },
        },
      },
    },
    '/api/clinics/{id}/approve': {
      patch: {
        tags: ['Clinics'],
        summary: 'Approve or reject clinic verification (Admin)',
        description: 'Updates clinic verification status to approved or rejected.',
        parameters: [
          { name: 'id', in: 'path', required: true, schema: { type: 'string' }, description: 'Clinic identifier' },
        ],
        requestBody: {
          required: false,
          content: {
            'application/json': {
              schema: {
                type: 'object',
                properties: {
                  approved: { type: 'boolean', default: true },
                },
              },
            },
          },
        },
        responses: {
          '200': {
            description: 'Clinic verification updated',
            content: {
              'application/json': {
                schema: {
                  type: 'object',
                  properties: {
                    success: { type: 'boolean', example: true },
                    data: { $ref: '#/components/schemas/Clinic' },
                  },
                },
              },
            },
          },
        },
      },
    },
    '/api/doctors': {
      get: {
        tags: ['Doctors'],
        summary: 'Search & filter doctor directory',
        description: 'Retrieve doctors filtered by specialty, clinic, or search query.',
        parameters: [
          { name: 'categoryId', in: 'query', schema: { type: 'string' }, description: 'Specialty category identifier' },
          { name: 'clinicId', in: 'query', schema: { type: 'string' }, description: 'Associated clinic ID' },
          { name: 'search', in: 'query', schema: { type: 'string' }, description: 'Search term for name or qualifications' },
        ],
        responses: {
          '200': {
            description: 'List of doctors',
            content: {
              'application/json': {
                schema: {
                  type: 'object',
                  properties: {
                    success: { type: 'boolean', example: true },
                    count: { type: 'integer', example: 8 },
                    data: {
                      type: 'array',
                      items: { $ref: '#/components/schemas/Doctor' },
                    },
                  },
                },
              },
            },
          },
        },
      },
    },
    '/api/doctors/{id}': {
      get: {
        tags: ['Doctors'],
        summary: 'Get doctor profile with slots and reviews',
        description: 'Fetches full doctor profile, upcoming OPD schedules, and patient reviews.',
        parameters: [
          { name: 'id', in: 'path', required: true, schema: { type: 'string' }, description: 'Doctor identifier' },
        ],
        responses: {
          '200': {
            description: 'Doctor details retrieved',
            content: {
              'application/json': {
                schema: {
                  type: 'object',
                  properties: {
                    success: { type: 'boolean', example: true },
                    data: { $ref: '#/components/schemas/Doctor' },
                    slots: {
                      type: 'array',
                      items: { $ref: '#/components/schemas/Slot' },
                    },
                    reviews: {
                      type: 'array',
                      items: { $ref: '#/components/schemas/Review' },
                    },
                  },
                },
              },
            },
          },
          '404': {
            description: 'Doctor not found',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/ErrorResponse' },
              },
            },
          },
        },
      },
    },
    '/api/slots': {
      get: {
        tags: ['Slots'],
        summary: 'Get available OPD slots',
        description: 'Query available OPD slots filtered by doctor and date.',
        parameters: [
          { name: 'doctorId', in: 'query', schema: { type: 'string' }, description: 'Doctor ID' },
          { name: 'date', in: 'query', schema: { type: 'string' }, description: 'Date in YYYY-MM-DD' },
        ],
        responses: {
          '200': {
            description: 'Slots list retrieved',
            content: {
              'application/json': {
                schema: {
                  type: 'object',
                  properties: {
                    success: { type: 'boolean', example: true },
                    count: { type: 'integer' },
                    data: {
                      type: 'array',
                      items: { $ref: '#/components/schemas/Slot' },
                    },
                  },
                },
              },
            },
          },
        },
      },
    },
    '/api/slots/hold': {
      post: {
        tags: ['Slots'],
        summary: 'Acquire atomic hold on an OPD slot',
        description: 'Locks slot for 5 minutes preventing concurrent race conditions. Returns a secure holdToken required to finalize booking.',
        requestBody: {
          required: true,
          content: {
            'application/json': {
              schema: { $ref: '#/components/schemas/HoldSlot' },
            },
          },
        },
        responses: {
          '200': {
            description: 'Atomic hold successfully acquired',
            content: {
              'application/json': {
                schema: {
                  type: 'object',
                  properties: {
                    success: { type: 'boolean', example: true },
                    slot: { $ref: '#/components/schemas/Slot' },
                    holdToken: { type: 'string', example: 'hold_99a8b7c6d5' },
                    expiresAt: { type: 'integer', example: 1772338000000 },
                  },
                },
              },
            },
          },
          '409': {
            description: 'Slot is already held or booked by another patient',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/ErrorResponse' },
              },
            },
          },
        },
      },
    },
    '/api/slots/release': {
      post: {
        tags: ['Slots'],
        summary: 'Release active slot hold',
        description: 'Releases a held slot back to open availability if user cancels before booking.',
        requestBody: {
          required: true,
          content: {
            'application/json': {
              schema: { $ref: '#/components/schemas/ReleaseSlot' },
            },
          },
        },
        responses: {
          '200': {
            description: 'Slot released back to open status',
            content: {
              'application/json': {
                schema: {
                  type: 'object',
                  properties: {
                    success: { type: 'boolean', example: true },
                    message: { type: 'string', example: 'Slot released' },
                  },
                },
              },
            },
          },
          '400': {
            description: 'Invalid hold token or slot is already booked',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/ErrorResponse' },
              },
            },
          },
        },
      },
    },
    '/api/bookings': {
      post: {
        tags: ['Bookings'],
        summary: 'Create confirmed OPD appointment and queue token',
        description: 'Finalizes booking using the acquired holdToken and records explicit DPDP Act 2025 consent.',
        requestBody: {
          required: true,
          content: {
            'application/json': {
              schema: { $ref: '#/components/schemas/CreateBooking' },
            },
          },
        },
        responses: {
          '201': {
            description: 'Booking created with sequential queue token',
            content: {
              'application/json': {
                schema: {
                  type: 'object',
                  properties: {
                    success: { type: 'boolean', example: true },
                    data: { $ref: '#/components/schemas/Booking' },
                  },
                },
              },
            },
          },
          '400': {
            description: 'Missing DPDP consent or invalid phone number',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/ErrorResponse' },
              },
            },
          },
          '409': {
            description: 'Slot hold expired or invalid hold token',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/ErrorResponse' },
              },
            },
          },
        },
      },
    },
    '/api/bookings/patient/{patientPhoneOrId}': {
      get: {
        tags: ['Bookings'],
        summary: 'Get all bookings for a patient',
        description: 'Retrieves active and historical OPD appointments matching patient phone or ID.',
        parameters: [
          { name: 'patientPhoneOrId', in: 'path', required: true, schema: { type: 'string' } },
        ],
        responses: {
          '200': {
            description: 'Patient bookings retrieved',
            content: {
              'application/json': {
                schema: {
                  type: 'object',
                  properties: {
                    success: { type: 'boolean', example: true },
                    count: { type: 'integer' },
                    data: {
                      type: 'array',
                      items: { $ref: '#/components/schemas/Booking' },
                    },
                  },
                },
              },
            },
          },
        },
      },
    },
    '/api/bookings/{id}/status': {
      patch: {
        tags: ['Bookings'],
        summary: 'Update live queue token status',
        description: 'Progresses queue token state across waiting, in_progress, done, cancelled, no_show.',
        parameters: [
          { name: 'id', in: 'path', required: true, schema: { type: 'string' } },
        ],
        requestBody: {
          required: true,
          content: {
            'application/json': {
              schema: { $ref: '#/components/schemas/UpdateBookingStatus' },
            },
          },
        },
        responses: {
          '200': {
            description: 'Queue token status updated',
            content: {
              'application/json': {
                schema: {
                  type: 'object',
                  properties: {
                    success: { type: 'boolean', example: true },
                    data: { $ref: '#/components/schemas/Booking' },
                  },
                },
              },
            },
          },
        },
      },
    },
    '/api/triage/assess': {
      post: {
        tags: ['Triage'],
        summary: 'Clinical AI symptom triage & red-flag detection',
        description: 'Evaluates patient symptoms, flags urgent cardiac/stroke/respiratory emergencies, recommends medical specialty, and returns regional language guidance.',
        requestBody: {
          required: true,
          content: {
            'application/json': {
              schema: { $ref: '#/components/schemas/TriageAssessmentRequest' },
            },
          },
        },
        responses: {
          '200': {
            description: 'Clinical triage assessment generated',
            content: {
              'application/json': {
                schema: {
                  type: 'object',
                  properties: {
                    success: { type: 'boolean', example: true },
                    data: { $ref: '#/components/schemas/TriageAssessment' },
                  },
                },
              },
            },
          },
          '400': {
            description: 'Symptoms text too short or invalid',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/ErrorResponse' },
              },
            },
          },
        },
      },
    },
    '/api/privacy/export/{phone}': {
      get: {
        tags: ['Privacy'],
        summary: 'DPDP Section 12 Data Portability Export',
        description: 'Generates compliant machine-readable JSON package containing all bookings, consent records, and review history.',
        parameters: [
          { name: 'phone', in: 'path', required: true, schema: { type: 'string' }, description: 'Patient registered phone number' },
        ],
        responses: {
          '200': {
            description: 'Export package generated',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/DPDPExport' },
              },
            },
          },
        },
      },
    },
    '/api/privacy/erasure': {
      post: {
        tags: ['Privacy'],
        summary: 'DPDP Section 12 Right to Erasure / Anonymization',
        description: 'Permanently anonymizes patient PII and pseudonymizes historical medical records while preserving epidemiological counters.',
        requestBody: {
          required: true,
          content: {
            'application/json': {
              schema: { $ref: '#/components/schemas/PrivacyErasure' },
            },
          },
        },
        responses: {
          '200': {
            description: 'Data successfully anonymized and erased',
            content: {
              'application/json': {
                schema: {
                  type: 'object',
                  properties: {
                    success: { type: 'boolean', example: true },
                    message: { type: 'string' },
                    erasedRecordsCount: { type: 'integer' },
                  },
                },
              },
            },
          },
        },
      },
    },
    '/api/privacy/audit-logs': {
      get: {
        tags: ['Privacy'],
        summary: 'Audit log of DPDP compliance operations',
        description: 'Immutable system audit trail tracking consent grants, data accesses, exports, and erasures.',
        responses: {
          '200': {
            description: 'Audit logs list',
            content: {
              'application/json': {
                schema: {
                  type: 'object',
                  properties: {
                    success: { type: 'boolean', example: true },
                    count: { type: 'integer' },
                    data: {
                      type: 'array',
                      items: { $ref: '#/components/schemas/AuditLog' },
                    },
                  },
                },
              },
            },
          },
        },
      },
    },
    '/api/reviews': {
      post: {
        tags: ['Reviews'],
        summary: 'Submit doctor review and rating',
        description: 'Submits verified patient review with 1-5 star rating and comment.',
        requestBody: {
          required: true,
          content: {
            'application/json': {
              schema: { $ref: '#/components/schemas/CreateReview' },
            },
          },
        },
        responses: {
          '201': {
            description: 'Review recorded',
            content: {
              'application/json': {
                schema: {
                  type: 'object',
                  properties: {
                    success: { type: 'boolean', example: true },
                    data: { $ref: '#/components/schemas/Review' },
                  },
                },
              },
            },
          },
        },
      },
    },
    '/api/reviews/{id}/toggle-hide': {
      patch: {
        tags: ['Reviews'],
        summary: 'Doctor review moderation (Max 10 hide quota)',
        description: 'Allows doctor to hide a review with a 10-hide quota cap without skewing the mathematical rating.',
        parameters: [
          { name: 'id', in: 'path', required: true, schema: { type: 'string' } },
        ],
        requestBody: {
          required: true,
          content: {
            'application/json': {
              schema: { $ref: '#/components/schemas/ToggleHideReview' },
            },
          },
        },
        responses: {
          '200': {
            description: 'Review visibility toggled',
            content: {
              'application/json': {
                schema: {
                  type: 'object',
                  properties: {
                    success: { type: 'boolean', example: true },
                    review: { $ref: '#/components/schemas/Review' },
                    currentHiddenCount: { type: 'integer', example: 1 },
                    maxAllowed: { type: 'integer', example: 10 },
                  },
                },
              },
            },
          },
          '400': {
            description: 'Hidden review quota limit (10) reached',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/ErrorResponse' },
              },
            },
          },
        },
      },
    },
    '/api/docs/spec.json': {
      get: {
        tags: ['Validation'],
        summary: 'Raw OpenAPI 3.0.3 Specification JSON',
        description: 'Returns the machine-readable OpenAPI specification file.',
        responses: {
          '200': {
            description: 'Complete OpenAPI 3.0.3 JSON document',
            content: {
              'application/json': {
                schema: { type: 'object' },
              },
            },
          },
        },
      },
    },
    '/api/docs/validate': {
      post: {
        tags: ['Validation'],
        summary: 'Validate Request Payload Against Swagger Schemas',
        description: 'Performs live schema validation against the registered OpenAPI and Zod schemas for any API endpoint.',
        requestBody: {
          required: true,
          content: {
            'application/json': {
              schema: {
                type: 'object',
                required: ['endpoint', 'method', 'payload'],
                properties: {
                  endpoint: { type: 'string', example: '/api/auth/otp/request' },
                  method: { type: 'string', enum: ['GET', 'POST', 'PUT', 'PATCH', 'DELETE'], example: 'POST' },
                  payload: {
                    type: 'object',
                    example: { phone: '9876543210' },
                  },
                },
              },
            },
          },
        },
        responses: {
          '200': {
            description: 'Validation report',
            content: {
              'application/json': {
                schema: { $ref: '#/components/schemas/ValidationResult' },
              },
            },
          },
        },
      },
    },
  },
  components: {
    schemas: {
      HealthResponse: {
        type: 'object',
        properties: {
          status: { type: 'string', example: 'healthy' },
          uptimeSeconds: { type: 'number', example: 124.5 },
          compliance: {
            type: 'object',
            properties: {
              regime: { type: 'string', example: 'DPDP Act 2023 / Rules 2025' },
              consentTracking: { type: 'boolean', example: true },
              rightToErasure: { type: 'boolean', example: true },
              auditLogsActive: { type: 'boolean', example: true },
            },
          },
        },
      },
      OtpRequest: {
        type: 'object',
        required: ['phone'],
        properties: {
          phone: { type: 'string', example: '9876543210', description: '10-digit Indian mobile number' },
        },
      },
      OtpResponse: {
        type: 'object',
        properties: {
          success: { type: 'boolean', example: true },
          message: { type: 'string', example: 'OTP sent successfully' },
          expiresInSeconds: { type: 'integer', example: 300 },
          demoOtp: { type: 'string', example: '123456', description: 'Available in local sandbox mode' },
        },
      },
      OtpVerify: {
        type: 'object',
        required: ['phone', 'otp'],
        properties: {
          phone: { type: 'string', example: '9876543210' },
          otp: { type: 'string', example: '123456' },
          name: { type: 'string', example: 'Priya Sharma' },
        },
      },
      DoctorRegister: {
        type: 'object',
        required: ['name', 'phone', 'specialty', 'registrationNumber', 'stateMedicalCouncil', 'experienceYears', 'consultationFee', 'clinicId', 'qualifications', 'languages'],
        properties: {
          name: { type: 'string', example: 'Dr. Anita Roy' },
          phone: { type: 'string', example: '9876543211' },
          specialty: { type: 'string', example: 'Cardiology' },
          registrationNumber: { type: 'string', example: 'WBMC-88741' },
          stateMedicalCouncil: { type: 'string', example: 'West Bengal Medical Council' },
          experienceYears: { type: 'integer', example: 14 },
          consultationFee: { type: 'number', example: 600 },
          clinicId: { type: 'string', example: 'c1' },
          qualifications: { type: 'array', items: { type: 'string' }, example: ['MBBS', 'MD (Cardiology)'] },
          languages: { type: 'array', items: { type: 'string' }, example: ['English', 'Bengali', 'Hindi'] },
          about: { type: 'string', example: 'Senior Cardiologist specializing in preventive cardiology.' },
        },
      },
      DoctorLogin: {
        type: 'object',
        required: ['phone', 'registrationNumber'],
        properties: {
          phone: { type: 'string', example: '9876543211' },
          registrationNumber: { type: 'string', example: 'WBMC-88741' },
        },
      },
      ClinicRegister: {
        type: 'object',
        required: ['name', 'phone', 'area', 'address', 'pinCode', 'city', 'state'],
        properties: {
          name: { type: 'string', example: 'Apex Polyclinic & Diagnostic Centre' },
          phone: { type: 'string', example: '9876543212' },
          area: { type: 'string', example: 'Salt Lake Sector 1' },
          address: { type: 'string', example: 'Block BD-45, Near City Centre 1' },
          pinCode: { type: 'string', example: '700064' },
          city: { type: 'string', example: 'Kolkata' },
          state: { type: 'string', example: 'West Bengal' },
          facilities: { type: 'array', items: { type: 'string' }, example: ['Pharmacy', 'ECG', 'Blood Collection'] },
          operatingHours: { type: 'string', example: '08:00 AM - 09:00 PM' },
        },
      },
      AdminMfaVerify: {
        type: 'object',
        required: ['username', 'password', 'mfaCode'],
        properties: {
          username: { type: 'string', example: 'admin@medicarelocal.in' },
          password: { type: 'string', example: 'Admin@2025#Sec' },
          mfaCode: { type: 'string', example: '849201' },
        },
      },
      HoldSlot: {
        type: 'object',
        required: ['slotId', 'patientId'],
        properties: {
          slotId: { type: 'string', example: 's101' },
          patientId: { type: 'string', example: 'pat-9876543210' },
        },
      },
      ReleaseSlot: {
        type: 'object',
        required: ['slotId', 'holdToken'],
        properties: {
          slotId: { type: 'string', example: 's101' },
          holdToken: { type: 'string', example: 'hold_99a8b7c6d5' },
        },
      },
      CreateBooking: {
        type: 'object',
        required: ['slotId', 'holdToken', 'patientName', 'patientPhone', 'dpdpConsentAccepted'],
        properties: {
          slotId: { type: 'string', example: 's101' },
          holdToken: { type: 'string', example: 'hold_99a8b7c6d5' },
          patientName: { type: 'string', example: 'Rajesh Mukherjee' },
          patientPhone: { type: 'string', example: '9876543210' },
          patientAge: { type: 'integer', example: 34 },
          patientGender: { type: 'string', enum: ['male', 'female', 'other'], example: 'male' },
          symptoms: { type: 'string', example: 'Persistent dry cough and mild fever for 3 days.' },
          dpdpConsentAccepted: { type: 'boolean', example: true },
        },
      },
      UpdateBookingStatus: {
        type: 'object',
        required: ['status'],
        properties: {
          status: { type: 'string', enum: ['waiting', 'in_progress', 'done', 'cancelled', 'no_show'], example: 'in_progress' },
          notes: { type: 'string', example: 'Patient checked in at reception desk.' },
        },
      },
      TriageAssessmentRequest: {
        type: 'object',
        required: ['symptoms'],
        properties: {
          symptoms: { type: 'string', example: 'Sudden chest heaviness radiating to left arm with cold sweats' },
          age: { type: 'integer', example: 52 },
          gender: { type: 'string', enum: ['male', 'female', 'other'], example: 'male' },
          language: { type: 'string', example: 'en' },
        },
      },
      TriageAssessment: {
        type: 'object',
        properties: {
          urgencyLevel: { type: 'string', enum: ['emergency', 'high', 'medium', 'routine'] },
          isEmergency: { type: 'boolean' },
          recommendedSpecialty: { type: 'string' },
          specialtyReason: { type: 'string' },
          redFlags: { type: 'array', items: { type: 'string' } },
          firstAidGuidance: { type: 'array', items: { type: 'string' } },
          disclaimer: { type: 'string' },
        },
      },
      PrivacyErasure: {
        type: 'object',
        required: ['phone', 'confirmAcknowledgement'],
        properties: {
          phone: { type: 'string', example: '9876543210' },
          reason: { type: 'string', example: 'User requested account closure.' },
          confirmAcknowledgement: { type: 'boolean', example: true },
        },
      },
      CreateReview: {
        type: 'object',
        required: ['doctorId', 'patientName', 'patientPhone', 'rating', 'text'],
        properties: {
          doctorId: { type: 'string', example: 'doc-1' },
          patientName: { type: 'string', example: 'Sourav Ganguly' },
          patientPhone: { type: 'string', example: '9876543210' },
          rating: { type: 'number', minimum: 1, maximum: 5, example: 5 },
          text: { type: 'string', example: 'Dr. Sen was extremely patient and diagnosed accurately.' },
          bookingId: { type: 'string', example: 'bk-101' },
        },
      },
      ToggleHideReview: {
        type: 'object',
        required: ['doctorId'],
        properties: {
          doctorId: { type: 'string', example: 'doc-1' },
          reason: { type: 'string', example: 'Violates civil discourse guidelines' },
        },
      },
      Clinic: {
        type: 'object',
        properties: {
          id: { type: 'string', example: 'c1' },
          name: { type: 'string', example: 'Lifecare Polyclinic' },
          phone: { type: 'string', example: '9876543212' },
          area: { type: 'string', example: 'Ballygunge' },
          address: { type: 'string', example: '12 Dover Lane' },
          pinCode: { type: 'string', example: '700019' },
          city: { type: 'string', example: 'Kolkata' },
          state: { type: 'string', example: 'West Bengal' },
          facilities: { type: 'array', items: { type: 'string' } },
          isVerified: { type: 'boolean' },
          approved: { type: 'boolean' },
        },
      },
      Doctor: {
        type: 'object',
        properties: {
          id: { type: 'string', example: 'doc-1' },
          name: { type: 'string', example: 'Dr. Rajesh Sengupta' },
          phone: { type: 'string', example: '9876543211' },
          specialty: { type: 'string', example: 'Cardiologist' },
          registrationNumber: { type: 'string', example: 'WBMC-45982' },
          stateMedicalCouncil: { type: 'string', example: 'West Bengal Medical Council' },
          experienceYears: { type: 'integer', example: 16 },
          consultationFee: { type: 'number', example: 700 },
          rating: { type: 'number', example: 4.8 },
          reviewCount: { type: 'integer', example: 24 },
          hiddenReviewCount: { type: 'integer', example: 0 },
        },
      },
      Slot: {
        type: 'object',
        properties: {
          id: { type: 'string', example: 's101' },
          doctorId: { type: 'string', example: 'doc-1' },
          clinicId: { type: 'string', example: 'c1' },
          date: { type: 'string', example: '2026-08-30' },
          startTime: { type: 'string', example: '10:00 AM' },
          endTime: { type: 'string', example: '10:15 AM' },
          status: { type: 'string', enum: ['available', 'held', 'booked'] },
          holdExpiresAt: { type: 'integer' },
        },
      },
      Booking: {
        type: 'object',
        properties: {
          id: { type: 'string', example: 'bk-20260830-001' },
          slotId: { type: 'string', example: 's101' },
          doctorId: { type: 'string', example: 'doc-1' },
          clinicId: { type: 'string', example: 'c1' },
          patientName: { type: 'string', example: 'Aarav Patel' },
          patientPhone: { type: 'string', example: '+91 98765 43210' },
          tokenNumber: { type: 'integer', example: 4 },
          status: { type: 'string', enum: ['waiting', 'in_progress', 'done', 'cancelled', 'no_show'] },
          createdAt: { type: 'integer' },
        },
      },
      Review: {
        type: 'object',
        properties: {
          id: { type: 'string', example: 'rev-1' },
          doctorId: { type: 'string', example: 'doc-1' },
          patientName: { type: 'string', example: 'Kunal Sen' },
          rating: { type: 'number', example: 5 },
          text: { type: 'string', example: 'Outstanding doctor, very patient.' },
          isHidden: { type: 'boolean', example: false },
          createdAt: { type: 'integer' },
        },
      },
      DPDPExport: {
        type: 'object',
        properties: {
          exportedAt: { type: 'string' },
          regime: { type: 'string' },
          subjectIdentifier: { type: 'string' },
          dataRecords: {
            type: 'object',
            properties: {
              appointments: { type: 'array', items: { $ref: '#/components/schemas/Booking' } },
              consentHistory: { type: 'array', items: { type: 'object' } },
              reviewsAuthored: { type: 'array', items: { $ref: '#/components/schemas/Review' } },
            },
          },
        },
      },
      AuditLog: {
        type: 'object',
        properties: {
          id: { type: 'string' },
          timestamp: { type: 'string' },
          action: { type: 'string' },
          performedBy: { type: 'string' },
          targetResource: { type: 'string' },
          complianceNote: { type: 'string' },
        },
      },
      AuthSuccessResponse: {
        type: 'object',
        properties: {
          success: { type: 'boolean', example: true },
          user: { type: 'object' },
          isNewUser: { type: 'boolean' },
        },
      },
      ValidationResult: {
        type: 'object',
        properties: {
          valid: { type: 'boolean' },
          endpoint: { type: 'string' },
          method: { type: 'string' },
          errors: {
            type: 'array',
            items: {
              type: 'object',
              properties: {
                field: { type: 'string' },
                message: { type: 'string' },
              },
            },
          },
        },
      },
      ErrorResponse: {
        type: 'object',
        properties: {
          success: { type: 'boolean', example: false },
          error: { type: 'string', example: 'Validation error description' },
          issues: {
            type: 'array',
            items: {
              type: 'object',
              properties: {
                field: { type: 'string' },
                message: { type: 'string' },
              },
            },
          },
        },
      },
    },
  },
};
