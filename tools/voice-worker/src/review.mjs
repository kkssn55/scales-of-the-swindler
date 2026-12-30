// Private operator diagnostics for ONE explicitly named review build.
// Never accept a trace ID or a log switch from the player. Hashing an
// existing random ticket avoids both a reusable credential and a DB trip.
const enc = new TextEncoder();
async function digest(value) {
  const bytes = typeof value === 'string' ? enc.encode(value) : value;
  const hash = await crypto.subtle.digest('SHA-256', bytes);
  return Array.from(new Uint8Array(hash), x => x.toString(16).padStart(2,'0')).join('');
}

export function modelReceipt(meta, response, expected) {
  if (!meta) return;
  const usage = response?.usageMetadata;
  const model = response?.modelVersion;
  // Require provider metadata in addition to the safety and JSON checks
  // performed by the adapter. Do not retain the response ID or token counts.
  meta.identified = typeof model === 'string' &&
    (model === expected || (model.startsWith(expected + '-') && /^\d{3}$/.test(model.slice(expected.length+1)))) &&
    typeof response.responseId === 'string' && response.responseId.trim().length > 0 &&
    ['promptTokenCount','candidatesTokenCount','totalTokenCount'].every(k => Number.isSafeInteger(usage?.[k]) && usage[k]>0) &&
    usage.totalTokenCount >= usage.promptTokenCount + usage.candidatesTokenCount;
}

export function reviewFor(env, request, ctx, transport) {
  const build = env.BOSS_PROOF_BUILD;
  if (!build || build !== request.headers.get('X-RS-Build') ||
      !String(env.BOSS_TALK_BUILDS || '').split(',').some(b => b.trim()===build)) return null;
  const host = new URL(request.url).hostname;
  const test = transport !== fetch || /(^|\.)(localhost|test|invalid|example|local|example\.(com|net|org))$/.test(host) ||
    !host.includes('.') || /^[0-9.]+$/.test(host);
  const prefix = 'RS-REVIEW|1|' + (test ? 'fixture' : 'provider') + '|';
  const meta = {};
  const issue = reason => {
    try { console.log(prefix+'issue|'+reason); } catch { /* logging is optional */ }
  };
  function record(cue,text,fields,pcm) {
    try {
      const task = Promise.all([digest('comon-review-v1\n'+cue), digest('comon-line-v1\n'+cue+'\n'+text),
        pcm ? digest(pcm) : null]).then(([id,line,audio])=>{
        // Only constants, canonical IDs, validated enumerations, numeric
        // fields and digests. In particular, never serialize an Error object.
        console.log(prefix+[fields[0],id.slice(0,32),...fields.slice(1),line,...(audio?[audio]:[])].join('|'));
      }).catch(()=>{});
      ctx.waitUntil(task);
    } catch { /* An operator log can never cancel a ruling or speech. */ }
  }
  return {
    meta,
    failure(stage) {
      const code = Number.isInteger(meta.status) && meta.status>=400 && meta.status<=599 ? meta.status : 'unconfirmed';
      issue(stage+'|'+code);
    },
    turn(cue, state, result, revision) {
      if (!meta.identified) { issue('missing-model-receipt'); return; }
      record(cue,result.line_ko,['turn',env.BOSS_MODEL,state.boss_id,state.deal_index,
        result.action.type,result.action.magnitude,revision]);
    },
    clip(cue,line,model,hit,pcm) {
      record(cue,line.text,['voice',model,line.actor,hit?'hit':'miss',pcm.byteLength/2,line.revision],pcm);
    },
  };
}
