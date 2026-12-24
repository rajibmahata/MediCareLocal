import { Request, Response, NextFunction } from 'express';
import { ZodSchema, ZodError } from 'zod';

export interface ValidationTarget {
  body?: ZodSchema<any>;
  query?: ZodSchema<any>;
  params?: ZodSchema<any>;
}

export function validateRequest(schemas: ValidationTarget) {
  return async (req: Request, res: Response, next: NextFunction): Promise<void> => {
    try {
      if (schemas.params) {
        req.params = await schemas.params.parseAsync(req.params);
      }
      if (schemas.query) {
        req.query = await schemas.query.parseAsync(req.query);
      }
      if (schemas.body) {
        req.body = await schemas.body.parseAsync(req.body);
      }
      next();
    } catch (error) {
      if (error instanceof ZodError) {
        const rawIssues = (error as any).issues || (error as any).errors || [];
        const issues = rawIssues.map((err: any) => ({
          path: Array.isArray(err.path) ? err.path.join('.') : '',
          field: Array.isArray(err.path) && err.path[err.path.length - 1] ? String(err.path[err.path.length - 1]) : 'root',
          message: err.message || 'Validation error',
          code: err.code || 'custom',
        }));

        res.status(400).json({
          success: false,
          error: issues[0]?.message || 'Validation failed',
          issues,
          timestamp: new Date().toISOString(),
        });
        return;
      }
      next(error);
    }
  };
}
