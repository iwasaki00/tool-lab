// A WebGL2 compositor. All positions and clip rectangles are in unrotated CSS pixels.
const vs=`#version 300 es
uniform vec4 box;
uniform vec2 view;
uniform vec2 turn;
out vec2 uv;
out vec2 pos;
void main(){
 uv=vec2(gl_VertexID&1, gl_VertexID>>1);
 pos=box.xy+uv*box.zw;
 vec2 delta=pos-view*.5;
 vec2 p=mat2(turn.x,turn.y,-turn.y,turn.x)*delta;
 gl_Position=vec4(p*vec2(2.,-2.)/view,0.,1.);
}`
const fs=`#version 300 es
precision highp float;
in vec2 uv;
in vec2 pos;
uniform sampler2D pic;
uniform vec4 bounds;
uniform vec4 tint;
uniform float alpha;
out vec4 frag;
void main(){
 if(any(lessThan(pos,bounds.xy)) || any(greaterThan(pos,bounds.zw))) discard;
 vec3 color=texture(pic,uv).rgb;
 frag=vec4(mix(color,tint.rgb,tint.a),alpha);
}`
export class Compositor {
 constructor(base,notify){
  this.canvas=document.createElement('canvas')
  this.canvas.className='compositor'
  this.canvas.setAttribute('aria-hidden','true')
  this.canvas.hidden=true
  base.after(this.canvas)
  this.textures=new Map();this.bytes=0;this.lost=false
  this.canvas.addEventListener('webglcontextlost',e=>{
   e.preventDefault();this.lost=true;this.textures.clear();this.bytes=0;notify(false)
  })
  this.canvas.addEventListener('webglcontextrestored',()=>{
   try{this.init();this.lost=false;notify(true)}catch{notify(false)}
  })
  this.gl=this.canvas.getContext('webgl2',{alpha:true,antialias:false,depth:false,stencil:false,powerPreference:'default'})
  if(!this.gl)throw Error('WebGL2 unavailable')
  this.init()
 }
 init(){
  const gl=this.gl,p=this.program=gl.createProgram()
  for(const [type,src] of [[gl.VERTEX_SHADER,vs],[gl.FRAGMENT_SHADER,fs]]){
   const s=gl.createShader(type);gl.shaderSource(s,src);gl.compileShader(s)
   if(!gl.getShaderParameter(s,gl.COMPILE_STATUS))throw Error(gl.getShaderInfoLog(s))
   gl.attachShader(p,s);gl.deleteShader(s)
  }
  gl.linkProgram(p)
  if(!gl.getProgramParameter(p,gl.LINK_STATUS))throw Error(gl.getProgramInfoLog(p))
  gl.useProgram(p)
  this.u=Object.fromEntries(['view','box','bounds','turn','alpha','tint'].map(k=>[k,gl.getUniformLocation(p,k)]))
  this.maxSize=gl.getParameter(gl.MAX_TEXTURE_SIZE)
  const ext=gl.getExtension('WEBGL_debug_renderer_info')
  this.device=ext?gl.getParameter(ext.UNMASKED_RENDERER_WEBGL):'取得不可'
  gl.enable(gl.BLEND);gl.blendFuncSeparate(gl.SRC_ALPHA,gl.ONE_MINUS_SRC_ALPHA,gl.ONE,gl.ONE_MINUS_SRC_ALPHA)
  gl.clearColor(0,0,0,0)
 }
 release(img){
  const t=this.textures.get(img)
  if(t){this.gl.deleteTexture(t.tex);this.bytes-=t.size;this.textures.delete(img)}
 }
 purge(){for(const k of this.textures.keys())this.release(k)}
 prepare(img,stats){
  if(!img||this.lost)return false
  let t=this.textures.get(img)
  if(t){this.textures.delete(img);this.textures.set(img,t);t.tick=this.tick;return true}
  if(img.width>this.maxSize||img.height>this.maxSize)throw Error('Texture too large')
  if(this.left<=0||this.uploaded>=this.allowance)return false
  const size=img.width*img.height*4,gl=this.gl
  if(size>this.cap)throw Error('Texture budget')
  for(const [k,v] of this.textures){
   if(size+this.bytes<=this.cap&&this.textures.size<32)break
   if(v.tick!==this.tick)this.release(k)
  }
  if(size+this.bytes>this.cap)return false
  const start=performance.now(),tex=gl.createTexture()
  if(!tex)throw Error('Texture allocation')
  gl.bindTexture(gl.TEXTURE_2D,tex)
  gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR)
  gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.LINEAR)
  gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE)
  gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE)
  gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA8,gl.RGBA,gl.UNSIGNED_BYTE,img)
  this.textures.set(img,{tex,size,tick:this.tick});this.bytes+=size;this.left--
  const ms=performance.now()-start;stats.add('upload',ms);this.uploaded+=ms
  return true
 }
 begin(base,w,h,angle,tick,profile){
  const gl=this.gl
  this.tick=tick;this.cap=profile.gpu*1048576;this.left=profile.uploads;this.allowance=profile.uploadMs;this.uploaded=0
  if(this.canvas.width!==base.width||this.canvas.height!==base.height){
   this.canvas.width=base.width;this.canvas.height=base.height
  }
  gl.viewport(0,0,this.canvas.width,this.canvas.height)
  gl.useProgram(this.program);gl.uniform2f(this.u.view,w,h);gl.uniform2f(this.u.turn,Math.cos(angle),Math.sin(angle))
 }
 clear(){this.gl.clear(this.gl.COLOR_BUFFER_BIT)}
 layer(im,b,a,clip,c,mix){
  const gl=this.gl,u=this.u,t=this.textures.get(im)
  if(!t)return
  gl.bindTexture(gl.TEXTURE_2D,t.tex)
  gl.uniform4f(u.box,b.x,b.y,b.w,b.h)
  if(clip)gl.uniform4f(u.bounds,clip.x,clip.y,clip.x+clip.w,clip.y+clip.h)
  else gl.uniform4f(u.bounds,-1e8,-1e8,1e8,1e8)
  const rgb=c?.TintRGB||0
  gl.uniform4f(u.tint,(rgb>>16)/255,(rgb>>8&255)/255,(rgb&255)/255,mix)
  gl.uniform1f(u.alpha,a)
  gl.drawArrays(gl.TRIANGLE_STRIP,0,4)
 }
}
