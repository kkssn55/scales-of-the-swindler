// Offline metadata generator. Does not access a provider or read a secret.
import {voiceRevision} from '../src/english-voice.mjs';

try {
  const [endpoint,build]=process.argv.slice(2);
  const url=new URL(endpoint);
  if (process.argv.length!==4 || endpoint!=='https://'+url.hostname+'/v1/boss' ||
      !/^(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,63}$/.test(url.hostname) ||
      !build || !/^[a-zA-Z0-9._-]{1,48}$/.test(build)) throw new Error();
  console.log(JSON.stringify({endpoint,build,revision:await voiceRevision()}));
} catch {
  console.error('Usage: node english/config.mjs https://your-host/v1/boss build-name');
  process.exitCode=1;
}
