import { HttpErrorResponse } from '@angular/common/http';

/**
 * Convierte un error de la API en mensajes para mostrar.
 * La API responde ProblemDetails: "detail" para reglas del negocio, "errors" para validaciones de campos.
 */
export function mensajesDeError(error: unknown): string[] {
  if (!(error instanceof HttpErrorResponse)) return ['Ocurrió un error inesperado.'];
  if (error.status === 0) return ['No se pudo conectar con el servidor. Revisá tu conexión.'];

  const cuerpo = error.error as { detail?: string; errors?: Record<string, string[]> } | null;
  if (cuerpo?.errors) return Object.values(cuerpo.errors).flat();
  if (cuerpo?.detail) return [cuerpo.detail];
  return ['Ocurrió un error inesperado. Probá de nuevo.'];
}
