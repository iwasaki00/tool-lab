const {chromium}=require('playwright'),assert=require('node:assert/strict'),url=require('url'),path=require('path')
async function main(){
 const browser=await chromium.launch()
 try{
 for(let f of ['photos','compare']){
  const p=await browser.newPage()
  const errors=[]
  p.on('pageerror',e=>errors.push(e.message))
  await p.goto(url.pathToFileURL(path.resolve('artifacts/animal-world/reports/'+f+'.html')).href)
  const n=await p.locator('article').count()
  assert.equal(n,f==='photos'?1000:40)
  await p.locator('button[data-filter]').nth(1).click()
  const count=await p.locator('article:visible').count()
  assert.equal(count,f==='photos'?200:2)
  await p.locator('article:visible img').first().click()
  await p.waitForFunction(()=>document.querySelector('dialog[open] img')?.naturalWidth>300)
  await p.locator('dialog button').click()
  assert.equal(errors.length,0)
  console.log(f,n,count,'PASS')
 }
 }finally{await browser.close()}
}
main().catch(e=>{console.error(e);process.exitCode=1})
