// Read-only. No hooks or repository-wide configuration changes.
const {execFileSync} = require('node:child_process')
const fs = require('node:fs')
const path = require('node:path')
const MiB = 1024 ** 2
const severity = bytes => bytes >= 100 * MiB ? 2 : bytes >= 50 * MiB ? 1 : 0

function git(args, input) {
  return execFileSync('git', args, {cwd:__dirname, input, encoding:'utf8', maxBuffer:128*MiB})
}
function check() {
  const blobs = new Map()
  const names = new Set()
  let warnings = 0, blocked = 0
  function report(file, bytes, source) {
    const level = severity(bytes)
    if (!level) return
    if (level === 2) blocked++
    else warnings++
    console.log(level === 2 ? 'STOP' : 'WARN', source, (bytes/MiB).toFixed(2), 'MiB', JSON.stringify(file))
  }
  for (const entry of git(['ls-files','--stage','-z','--','.']).split('\0')) {
    if (!entry) continue
    const i = entry.indexOf('\t')
    const [mode,oid,stage] = entry.slice(0,i).split(' ')
    if (stage !== '0') throw Error('未解決の競合があります')
    if (!mode.startsWith('100')) continue
    const file = entry.slice(i+1)
    if (!blobs.has(oid)) blobs.set(oid,[])
    blobs.get(oid).push(file)
  }
  if (blobs.size) {
    const rows = git(['cat-file','--batch-check=%(objectname) %(objectsize)'], [...blobs.keys()].join('\n')+'\n')
    for (const row of rows.trim().split('\n')) {
      const [oid,size] = row.split(' ')
      if (!blobs.has(oid) || !/^\d+$/.test(size)) throw Error('Gitオブジェクトを確認できません')
      for (const file of blobs.get(oid)) report(file,Number(size),'index')
    }
  }
  for (const file of git(['ls-files','-z','--modified','--others','--exclude-standard','--','.']).split('\0')) {
    if (!file || names.has(file)) continue
    names.add(file)
    const stat = fs.lstatSync(path.join(__dirname,file),{throwIfNoEntry:false})
    if (stat?.isFile()) report(file,stat.size,'working tree')
  }
  console.log('PHOTO MOSAIC LAB | 50–100 MiB 未満',warnings,'| 100 MiB 以上',blocked)
  if (blocked) process.exitCode = 1
}
try {
  if (process.argv[2] === '--self-test') {
    const assert = require('node:assert/strict')
    assert.deepEqual([50*MiB-1,50*MiB,100*MiB-1,100*MiB,192489658].map(severity),[0,1,1,2,2])
    console.log('Size thresholds OK')
  } else check()
} catch (e) {
  console.error(e.message)
  process.exitCode = 2
}
