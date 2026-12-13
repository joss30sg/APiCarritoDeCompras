/**
 * Producción: la API sirve también el frontend, así que basta una ruta relativa
 * (mismo dominio, sin CORS).
 */
export const environment = {
  production: true,
  apiUrl: '/api/v1'
};
