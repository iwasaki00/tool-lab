const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict')
for(const dir of process.argv.slice(2)){
  const file=name=>path.join(dir,name)
  const json=name=>{
    const s=fs.readFileSync(file(name),'utf8')
    assert.ok(!/[A-Za-z]:\\|GPSLatitude|GPSLongitude|ExifIFD|file:\/\/|\/Users\//i.test(s))
    return JSON.parse(s)
  }
  const manifest=json('manifest.json'), graph=new Map(),targets=new Map(manifest.works.map(w=>[w.id,w.target]))
  let count=0,auto=0,links=0
  for(const w of manifest.works){
    assert.ok(fs.existsSync(file(w.preview))&&fs.existsSync(file(w.image)))
    const {layout,direct}=json(w.map)
    assert.equal(layout.WorkId,w.id)
    assert.equal(layout.Cells.length,layout.Rows*layout.Columns)
    const edges=new Set()
    for(const c of layout.Cells){
      count++
      if(c.NextWorkId){
        assert.ok(targets.has(c.NextWorkId))
        if(targets.get(c.NextWorkId)===c.MaterialId)auto++
        edges.add(c.NextWorkId)
      }
      if(manifest.experiments)assert.ok(fs.existsSync(file(direct[c.MaterialId]+'.png')))
    }
    graph.set(w.id,edges);links+=edges.size
  }
  const seen=new Set([manifest.start])
  for(const id of seen)for(const dest of graph.get(id))seen.add(dest)
  for(const name of fs.readdirSync(dir)){
    if(/\.(png|jpg)$/.test(name))assert.ok(!fs.readFileSync(file(name)).includes('Exif\0\0'))
    assert.ok(!/\.pml$|catalog\.json/.test(name))
  }
  console.log({dir,count,auto,links,reachable:seen.size})
}
