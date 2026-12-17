// Only for test-templates.sh: makes "dotnet new" write part of the project and then fail.
import childProcess from 'node:child_process';
import { mkdirSync, writeFileSync } from 'node:fs';
import { syncBuiltinESMExports } from 'node:module';

const { spawnSync } = childProcess;
childProcess.spawnSync = (command, args, options) => {
  const name = args[args.indexOf('-n') + 1];
  if (args[0] !== 'new' || args[1] === 'install') return spawnSync(command, args, options);
  mkdirSync(name);
  writeFileSync(`${name}/part.txt`, '');
  return { status: 1, stdout: 'disk full', stderr: '' };
};
syncBuiltinESMExports();
