// SPDX-License-Identifier: AGPL-3.0-only
import { createRequire } from 'node:module';
import { bridge } from '../netease.mjs';

// Use only the CLI installed in this isolated package, never a shell command.
process.env.NCM_CLI_JS = createRequire(import.meta.url).resolve('@music163/ncm-cli');
const port = Number(process.env.PORT || 8789);
const host = process.env.HOST || '127.0.0.1';
const server = bridge(process.env.NCM_SEARCH_TOKEN);
server.listen(port, host, () => console.log('KTV search service listening on port', server.address().port));
