// Reads the rig lab HTML (read-only), evaluates its WSH/WART definitions and prints every weapon's raw pixels as JSON.
const fs=require('fs');const src=fs.readFileSync(process.argv[2],'utf8');
const a=src.indexOf('const WSH=');const b=src.indexOf('const WZ=');
if(a<0||b<0)throw new Error('WART block not found');
const {WSH,WART}=new Function(src.slice(a,b)+';return{WSH,WART}')();
const out={WSH,weapons:{}};
for(const n of Object.keys(WART)){const px=new Map(),put=(x,y,s,ol)=>px.set(x+','+y,{x,y,s,ol});
 const o={P:(x,y,s)=>put(x,y,s,1),N:(x,y,s)=>put(x,y,s,0),V:(x,y0,y1,s)=>{for(let y=y0;y<=y1;y++)put(x,y,s,1)},R:(x0,y0,x1,y1,s)=>{for(let y=y0;y<=y1;y++)for(let x=x0;x<=x1;x++)put(x,y,s,1)}};
 WART[n].d(o);out.weapons[n]=[...px.values()];}
process.stdout.write(JSON.stringify(out));
