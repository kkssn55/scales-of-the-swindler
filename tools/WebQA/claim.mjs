// Input bridge in the game's own HTML shell, with a stub WASM allocator.
// This never starts a Unity build, calls the proxy, or injects a game state.
import assert from 'node:assert/strict';
import {readFileSync} from 'node:fs';
import {chromium,webkit} from 'playwright';

const shell = readFileSync('tools/Web/index.html','utf8').split('<script>')[0]
  .replace(/<script[^>]*>[\s\S]*?<\/script>/g,'')
  .replace('url("Counter.webp")','none');
const bridge = readFileSync('Assets/Plugins/WebGL/ContestInput.jslib','utf8');
const fakeModule = String.raw`
  var LibraryManager={library:{}}, mergeInto=Object.assign, Module={canvas:document.querySelector('canvas')};
  var wire=[], lengthBytesUTF8=s=>new TextEncoder().encode(s).length;
  var _malloc=n=>wire.push(new Uint8Array(n));
  var stringToUTF8=(s,p,n)=>wire[p-1].set(new TextEncoder().encode(s));
  document.querySelector('#cover').hidden=true;
  window.keys=0;
  window.addEventListener('keydown',()=>keys++);
`;
const setup = () => {
  const w=innerWidth,h=innerHeight;
  const height=w<h?w/1.6:Math.min(h,w/1.34),width=Math.min(w,height*2.18);
  const canvas=Module.canvas;
  canvas.style.width=Math.round(width)+'px';
  canvas.style.height=Math.round(height)+'px';
  const b=canvas.getBoundingClientRect();
  const scale=Math.min(b.width/864,b.height/540);
  const x=b.width-(551-36)*scale, y=(b.height-510*scale)/2+291*scale;
  const result=LibraryManager.library.RiggedScale_ShowClaim(x/b.width,y/b.height,
      462*scale/b.width,75*scale/b.height,18*scale/b.height,64);
  const field=Module.rsContestField.field, box=field.getBoundingClientRect();
  return {result,count:document.querySelectorAll('textarea').length,
    visible:box.left>=b.left && box.right<=b.right && box.top>=b.top && box.bottom<=b.bottom,
    aligned:Math.abs(box.x-b.x-x)<=1 && Math.abs(box.y-b.y-y)<=1,
    touch:parseFloat(getComputedStyle(field).fontSize)>=16};
};
const state = () => LibraryManager.library.RiggedScale_ClaimState();
const read = () => {
  const p=LibraryManager.library.RiggedScale_ReadClaim();
  if (!p) return null;
  const raw=wire[p-1];
  if (raw.at(-1)!==0) throw Error('unterminated');
  return new TextDecoder('utf-8',{fatal:true}).decode(raw.subarray(0,-1));
};
const reset = () => LibraryManager.library.RiggedScale_ClearClaim();

for (const [name,engine] of [['chromium',chromium],['webkit',webkit]]) {
  const browser=await engine.launch({headless:true,timeout:180000,...(name==='chromium'?
    {executablePath:process.env.CHROME,args:['--disable-dev-shm-usage','--disable-background-networking']}: {})});
  try {
    for (const mobile of [false,true]) {
      const viewport=mobile ? {width:844,height:390} : {width:1280,height:720};
      const page=await browser.newPage({viewport,isMobile:mobile,hasTouch:mobile,offline:true,
        deviceScaleFactor:mobile?2:1});
      const errors=[];
      page.on('request',r=>{if (/^https?:/.test(r.url())) errors.push('unexpected network');});
      page.on('pageerror',e=>errors.push(String(e)));
      page.setDefaultTimeout(90000);
      await page.setContent(shell);
      await page.addScriptTag({content:fakeModule+'\n'+bridge});
      const editor=page.getByRole('textbox',{name:/보스/});
      const layout = async () => {
        assert.deepEqual(await page.evaluate(setup),{result:1,count:1,visible:true,aligned:true,touch:true});
      };
      await layout();
      assert.equal(await page.evaluate(state),1);
      if (mobile) await editor.tap(); else await editor.click();
      assert.equal(await page.evaluate(state),2);
      if (name==='chromium') {
        const cdp=await page.context().newCDPSession(page);
        await cdp.send('Input.imeSetComposition',{text:'ㄱ',selectionStart:1,selectionEnd:1});
        assert.equal(await page.evaluate(state),3);
        assert.equal(await page.evaluate(read),null);
        await page.keyboard.insertText('금');
        await cdp.detach();
        assert.equal(await page.evaluate(read),'금');
      }
      await editor.fill('');
      await page.evaluate(read);
      await editor.dispatchEvent('compositionstart');
      await editor.dispatchEvent('keydown',{key:'Enter',isComposing:true});
      assert.equal(await page.evaluate(state),3);
      assert.equal(await page.evaluate(read),null);
      await editor.dispatchEvent('compositionend');
      const text='다음엔 온도 조작 안 할게.';
      await editor.fill(text);
      assert.equal(await page.evaluate(read),text);
      assert.equal(await page.evaluate(read),null);
      await page.keyboard.press('Enter');
      assert.equal(await page.evaluate(state),1);
      assert.equal(await page.evaluate(()=>window.keys),0);
      assert.equal(await editor.inputValue(),text);
      await page.setViewportSize({width:390,height:844});
      await layout();
      await page.setViewportSize(viewport);
      await layout();
      assert.equal(await editor.inputValue(),text);
      await editor.fill('금\n거래');
      assert.equal(await page.evaluate(read),'금 거래');
      await editor.fill('담'.repeat(70));
      assert.equal(await page.evaluate(read),'담'.repeat(64));
      await editor.fill('');
      assert.equal(await page.evaluate(read),'');
      await editor.fill('그건 내 금이었지.');
      await page.keyboard.press('Escape');
      assert.equal(await page.evaluate(state),4);
      await page.evaluate(reset);
      assert.equal(await page.evaluate(state),0);
      assert.equal(await editor.count(),0);
      await layout();
      assert.equal(await editor.inputValue(),'');
      await editor.fill('내일 갚지.');
      await page.evaluate(()=>window.dispatchEvent(new Event('blur')));
      assert.equal(await page.evaluate(state),4);
      assert.equal(await editor.inputValue(),'');
      await page.evaluate(()=>window.dispatchEvent(new Event('pagehide')));
      assert.equal(await editor.count(),0);
      assert.deepEqual(errors,[]);
      await page.close();
      console.log('PASS',name,mobile?'touch':'desktop',name==='chromium'?'CDP IME + events':'composition events',
          'viewport, focus, Hangul, limits, cleanup, no network');
    }
  } finally { await browser.close(); }
}
