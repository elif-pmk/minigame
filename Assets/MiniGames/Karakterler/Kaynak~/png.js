// Minimal PNG decode/encode (8-bit RGB/RGBA/Gray/GrayA, non-interlaced)
const fs = require('fs'), zlib = require('zlib');
function decode(file){
  const b = fs.readFileSync(file);
  let p = 8, w, h, bd, ct, il, idat = [];
  while (p < b.length){
    const len = b.readUInt32BE(p), type = b.toString('ascii', p+4, p+8), d = b.subarray(p+8, p+8+len);
    if (type==='IHDR'){ w=d.readUInt32BE(0); h=d.readUInt32BE(4); bd=d[8]; ct=d[9]; il=d[12]; }
    else if (type==='IDAT') idat.push(d);
    else if (type==='IEND') break;
    p += 12+len;
  }
  if (bd!==8 || il!==0) throw new Error('unsupported '+bd+' '+il+' '+file);
  const ch = {0:1,2:3,4:2,6:4}[ct]; if(!ch) throw new Error('ct '+ct);
  const raw = zlib.inflateSync(Buffer.concat(idat));
  const stride = w*ch, out = Buffer.alloc(w*h*4), prev = Buffer.alloc(stride), cur = Buffer.alloc(stride);
  let rp = 0;
  for (let y=0;y<h;y++){
    const f = raw[rp++];
    for (let x=0;x<stride;x++){
      const a = x>=ch?cur[x-ch]:0, up = prev[x], c = x>=ch?prev[x-ch]:0, v = raw[rp++];
      let r;
      switch(f){case 0:r=v;break;case 1:r=v+a;break;case 2:r=v+up;break;case 3:r=v+((a+up)>>1);break;
        case 4:{const pp=a+up-c,pa=Math.abs(pp-a),pb=Math.abs(pp-up),pc=Math.abs(pp-c);r=v+(pa<=pb&&pa<=pc?a:pb<=pc?up:c);break;}
        default: throw new Error('filter '+f);}
      cur[x]=r&255;
    }
    for (let x=0;x<w;x++){
      const o=(y*w+x)*4, i=x*ch;
      if(ch===4){out[o]=cur[i];out[o+1]=cur[i+1];out[o+2]=cur[i+2];out[o+3]=cur[i+3];}
      else if(ch===3){out[o]=cur[i];out[o+1]=cur[i+1];out[o+2]=cur[i+2];out[o+3]=255;}
      else if(ch===2){out[o]=out[o+1]=out[o+2]=cur[i];out[o+3]=cur[i+1];}
      else {out[o]=out[o+1]=out[o+2]=cur[i];out[o+3]=255;}
    }
    cur.copy(prev);
  }
  return {w,h,ct,data:out};
}
const crcTable = (()=>{const t=new Int32Array(256);for(let n=0;n<256;n++){let c=n;for(let k=0;k<8;k++)c=c&1?0xedb88320^(c>>>1):c>>>1;t[n]=c;}return t;})();
function crc(buf){let c=-1;for(let i=0;i<buf.length;i++)c=crcTable[(c^buf[i])&255]^(c>>>8);return (c^-1)>>>0;}
function chunk(type,data){const l=Buffer.alloc(4);l.writeUInt32BE(data.length);const td=Buffer.concat([Buffer.from(type,'ascii'),data]);const c=Buffer.alloc(4);c.writeUInt32BE(crc(td));return Buffer.concat([l,td,c]);}
function encode(file,w,h,data){
  const raw=Buffer.alloc((w*4+1)*h);
  for(let y=0;y<h;y++){raw[y*(w*4+1)]=0;data.copy(raw,y*(w*4+1)+1,y*w*4,(y+1)*w*4);}
  const ihdr=Buffer.alloc(13);ihdr.writeUInt32BE(w,0);ihdr.writeUInt32BE(h,4);ihdr[8]=8;ihdr[9]=6;ihdr[10]=0;ihdr[11]=0;ihdr[12]=0;
  fs.writeFileSync(file,Buffer.concat([Buffer.from([137,80,78,71,13,10,26,10]),chunk('IHDR',ihdr),chunk('IDAT',zlib.deflateSync(raw,{level:9})),chunk('IEND',Buffer.alloc(0))]));
}
module.exports={decode,encode};
