// SPDX-License-Identifier: AGPL-3.0-only
// Isolated ESA CLI staging entry. No access to the live Bilibili routes.
import { ktv } from '../edge.mjs';

export default {
  async fetch(request, context, env) {
    const path = new URL(request.url).pathname;
    if (path === '/health' && request.method === 'GET') {
      return new Response(JSON.stringify({service:'ktv-netease', runtime:'edge',
        configured:Boolean(env?.NCM_SEARCH_URL && env?.NCM_SEARCH_TOKEN)}),
        {headers:{'Content-Type':'application/json','Cache-Control':'no-store'}});
    }
    if (path !== '/live/ktv/netease') return new Response(null,{status:404});
    return ktv(request, context, env);
  }
};
