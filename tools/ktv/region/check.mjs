// SPDX-License-Identifier: AGPL-3.0-only
// Run inside the target Node runtime. No account, API credentials or network needed.
import { execFile } from 'node:child_process';
import { createRequire } from 'node:module';
import { promisify } from 'node:util';
import { mkdtemp, rm } from 'node:fs/promises';
import { join } from 'node:path';
import { tmpdir } from 'node:os';

const cli = createRequire(import.meta.url).resolve('@music163/ncm-cli');
const dir = await mkdtemp(join(tmpdir(), 'ktv-probe-'));
try {
  const {stdout} = await promisify(execFile)(process.execPath, [cli, '--version'], {
    timeout:10000, windowsHide:true, cwd:dir,
    env:{ HOME:dir, USERPROFILE:dir, PATH:process.env.PATH, SystemRoot:process.env.SystemRoot }
  });
  if (stdout.trim() !== '0.1.7') throw new Error('Unexpected CLI version');
  console.log('Node', process.version, 'CLI 0.1.7, child process and temporary directory OK');
} finally {
  await rm(dir, {recursive:true,force:true});
}
