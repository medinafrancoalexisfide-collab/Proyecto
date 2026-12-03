/**
 * Ayudas para fechas "de calendario" (sin hora) en formato ISO "2026-12-10", como las manda la API.
 * Se calcula todo en UTC para que la zona horaria del navegador no corra un día las fechas.
 */

export function aFecha(iso: string): Date {
  const [a, m, d] = iso.split('-').map(Number);
  return new Date(Date.UTC(a, m - 1, d));
}

export function aIso(fecha: Date): string {
  return fecha.toISOString().slice(0, 10);
}

export function sumarDias(iso: string, dias: number): string {
  const f = aFecha(iso);
  f.setUTCDate(f.getUTCDate() + dias);
  return aIso(f);
}

/** 0 = lunes … 6 = domingo (la semana del calendario empieza el lunes). */
export function diaDeSemana(iso: string): number {
  return (aFecha(iso).getUTCDay() + 6) % 7;
}

export function esFinDeSemana(iso: string): boolean {
  return diaDeSemana(iso) >= 5;
}

const formatoLargo = new Intl.DateTimeFormat('es-AR', {
  weekday: 'long', day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'UTC',
});
const formatoAccesible = new Intl.DateTimeFormat('es-AR', {
  weekday: 'long', day: 'numeric', month: 'long', timeZone: 'UTC',
});
const formatoMes = new Intl.DateTimeFormat('es-AR', { month: 'long', year: 'numeric', timeZone: 'UTC' });

/** "jueves, 10/12/2026" */
export const fechaLarga = (iso: string) => formatoLargo.format(aFecha(iso));
const formatoCorto = new Intl.DateTimeFormat('es-AR', {
  weekday: 'short', day: '2-digit', month: '2-digit', year: 'numeric', timeZone: 'UTC',
});
/** "jue, 10/12/2026" */
export const fechaCorta = (iso: string) => formatoCorto.format(aFecha(iso));
/** "jueves, 10 de diciembre" (para lectores de pantalla) */
export const fechaAccesible = (iso: string) => formatoAccesible.format(aFecha(iso));
/** "diciembre de 2026" */
export const nombreMes = (anio: number, mes: number) => formatoMes.format(new Date(Date.UTC(anio, mes - 1, 1)));
