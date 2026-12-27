// Dev-server only. Browser requests stay same-origin for the secure session cookie.
// Configure the actual API origin, not a path or a browser-facing public URL.
const raw = process.env.PERTIME_API_TARGET?.trim() || 'https://127.0.0.1:8443';
const target = new URL(raw);
const loopback = ['localhost', '127.0.0.1', '[::1]'].includes(target.hostname);
if (!['http:', 'https:'].includes(target.protocol) || target.username || target.password ||
    target.pathname !== '/' || target.search || target.hash || (!loopback && target.protocol !== 'https:')) {
  throw new Error('PERTIME_API_TARGET must be an HTTP(S) origin; non-loopback targets require HTTPS.');
}
const proxy = {
  target: target.origin,
  changeOrigin: false,
  // Local development certificates only. Never disable TLS verification for remote targets.
  secure: !loopback,
};
module.exports = {
  '/api/**': { ...proxy, ws: true },
  '/health/**': { ...proxy },
};
