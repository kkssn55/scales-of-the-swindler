// COM:ON player only. A native editor preserves Hangul composition and the touch
// keyboard. This bridge has no network, clipboard access, logs or storage.
mergeInto(LibraryManager.library, {
    RiggedScale_ShowClaim: function(x, y, w, h, size, limit) {
        try {
            var canvas = Module.canvas;
            if (!canvas || !canvas.parentElement) return 0;
            var port = Module.rsContestField;
            if (!port) {
                var field = document.createElement('textarea');
                port = {field:field, canvas:canvas, changed:false, composing:false, cancel:false, entering:false};
                field.setAttribute('aria-label','보스에게 대꾸하기. 개인 정보는 쓰지 마세요.');
                field.setAttribute('lang','ko');
                field.setAttribute('autocomplete','off');
                field.setAttribute('autocapitalize','off');
                field.setAttribute('autocorrect','off');
                field.setAttribute('enterkeyhint','done');
                field.setAttribute('spellcheck','false');
                field.maxLength = limit;
                field.placeholder = '여기에 내 변명을 입력…';
                field.style.cssText = 'position:fixed;z-index:9999;box-sizing:border-box;margin:0;border:none;' +
                    'resize:none;border-radius:0;background:#120b0a;color:#fbedD0;padding:2px 4px;' +
                    'font:600 16px/1.3 system-ui,sans-serif;caret-color:#f3c16a;outline-color:#f3c16a;' +
                    'overflow:auto;touch-action:manipulation;user-select:text;-webkit-user-select:text;';
                field.addEventListener('input',function(){port.changed=true;});
                field.addEventListener('pointerdown',function(){port.entering=true;});
                field.addEventListener('pointercancel',function(){port.entering=false;});
                field.addEventListener('pointerup',function(){port.entering=false;});
                field.addEventListener('focus',function(){port.entering=false;});
                field.addEventListener('compositionstart',function(){port.composing=true;});
                field.addEventListener('compositionend',function(){port.composing=false;port.changed=true;});
                field.addEventListener('blur',function(){port.composing=false;port.changed=true;});
                var quiet = function(e){e.stopPropagation();};
                ['keydown','keypress','keyup','pointerdown','pointerup','touchstart','touchend'].forEach(function(type){
                    field.addEventListener(type,quiet);
                });
                field.addEventListener('keydown',function(e){
                    if (e.isComposing || port.composing || e.keyCode===229) return;
                    // Enter completes editing. Only the on-screen explicit send transmits.
                    if (e.key==='Enter') {e.preventDefault();field.blur();}
                    if (e.key==='Escape') {e.preventDefault();port.cancel=true;}
                });
                var abandon = function(){
                    field.value='';
                    port.cancel=true;
                };
                var visibility = function(){if (document.hidden) abandon();};
                port.scrub = function(){
                    field.value='';
                    field.remove();
                    window.removeEventListener('blur',abandon);
                    window.removeEventListener('pagehide',port.scrub);
                    document.removeEventListener('visibilitychange',visibility);
                    Module.rsContestField = null;
                };
                window.addEventListener('blur',abandon);
                window.addEventListener('pagehide',port.scrub);
                document.addEventListener('visibilitychange',visibility);
                canvas.parentElement.appendChild(field);
                Module.rsContestField = port;
            }
            var b = canvas.getBoundingClientRect();
            var s = port.field.style;
            s.left = Math.round(b.left+b.width*x)+'px';
            s.top = Math.round(b.top+b.height*y)+'px';
            s.width = Math.round(b.width*w)+'px';
            s.height = Math.round(b.height*h)+'px';
            // Keep the native font at 16px or above to avoid iOS focus zoom.
            s.fontSize = Math.max(16,Math.round(b.height*size))+'px';
            return 1;
        } catch (err) {return 0;}
    },
    RiggedScale_ClaimState: function() {
        var p=Module.rsContestField;
        if (!p) return 0;
        if (p.cancel) return 4;
        if (p.composing) return 3;
        return (p.entering || document.activeElement===p.field) && document.hasFocus() ? 2 : 1;
    },
    RiggedScale_ReadClaim: function() {
        var p=Module.rsContestField;
        if (!p || !p.changed || p.composing) return 0;
        p.changed=false;
        var text=p.field.value.replace(/[\r\n]+/g,' ').slice(0,p.field.maxLength);
        if (text!==p.field.value) p.field.value=text;
        var n=lengthBytesUTF8(text)+1;
        var data=_malloc(n);
        stringToUTF8(text,data,n);
        return data;
    },
    RiggedScale_ClearClaim: function() {
        var p=Module.rsContestField;
        if (!p) return;
        var active=document.activeElement===p.field;
        p.scrub();
        if (active && document.hasFocus()) p.canvas.focus({preventScroll:true});
    }
});
