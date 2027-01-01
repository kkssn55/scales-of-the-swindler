// Creates a standalone, offline hand-off. No service URL or server dependency.
import {readFileSync} from 'node:fs';

export function reviewPage(info,helpers) {
  const file=name=>readFileSync(new URL(name,import.meta.url),'utf8');
  const definitions=Object.entries(helpers).map(([name,value])=>
    'const '+name+' = '+(typeof value==='function' ? value.toString() : JSON.stringify(value))+';');
  const body=["'use strict';",'const info = '+JSON.stringify(info).replaceAll('<','\\u003c')+';',
    ...definitions,zipTakes.toString(),file('./review-client.js')].join('\n');
  if (/<\/script/i.test(body)) throw Error('Unexpected end of local script.');
  return file('./review-desk.html').replace('/* local review */',()=>body);
}

// A small, uncompressed ZIP with no downloaded dependencies. Only the fixed
// paths in an approved receipt can enter the archive. No original file names.
export function zipTakes(files) {
  const parts=[],directory=[],utf8=new TextEncoder();
  const table=new Uint32Array(256);
  for(let i=0;i<256;i++){
    let v=i;
    for(let j=0;j<8;j++)v=(v>>>1)^((v&1)?0xedb88320:0);
    table[i]=v;
  }
  function header(size) {
    const b=new Uint8Array(size),v=new DataView(b.buffer);
    return {b,u16:(i,x)=>v.setUint16(i,x,true),u32:(i,x)=>v.setUint32(i,x,true)};
  }
  if(files.size<2||files.size>125)throw Error('Unexpected pack size.');
  let offset=0,total=0;
  for(const [path,data] of files) {
    if(!/^(?:EnglishOpening\/lender_intro_first\.bytes|EnglishBoss\/(?:[a-z0-9_]+\.bytes|manifest\.json))$/.test(path) ||
       !(data instanceof Uint8Array) || data.length>480044 || path.length>128) throw Error('Unexpected pack entry.');
    const name=utf8.encode(path);
    let crc=-1;
    for(const byte of data)crc=table[(crc^byte)&255]^(crc>>>8);
    const local=header(30), index=header(46);
    local.u32(0,0x04034b50); index.u32(0,0x02014b50); index.u16(4,20);
    for(const [h,p] of [[local,4],[index,6]]){
      h.u16(p,20);h.u16(p+8,33); // DOS epoch, no host timestamps
      h.u32(p+10,~crc);h.u32(p+14,data.length);h.u32(p+18,data.length);
      h.u16(p+22,name.length);
    }
    index.u32(42,offset);
    parts.push(local.b,name,data); directory.push(index.b,name);
    offset+=30+name.length+data.length;
    total+=46+name.length;
  }
  const end=header(22);
  end.u32(0,0x06054b50);end.u16(8,files.size);end.u16(10,files.size);
  end.u32(12,total); end.u32(16,offset);
  return new Blob([...parts,...directory,end.b],{type:'application/zip'});
}
