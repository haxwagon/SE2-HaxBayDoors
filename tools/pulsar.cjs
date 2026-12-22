// Regenerate the tracked Pulsar sources from the standalone plugin and native projects.
// Run with --check to verify a checkout, or --descriptor to write a local XML for HEAD.
const fs = require('node:fs')
const path = require('node:path')
const assert = require('node:assert/strict')
const { execFileSync } = require('node:child_process')
const work = path.resolve(__dirname, '..')
const [name,id,tooltip,content] = require('./pulsar.json')
const repo = 'haxwagon/SE2-'+name
const source = path.join(work,'Pulsar')
const check = process.argv.includes('--check') || process.argv.includes('--descriptor')
const generated = new Set()
const normalize = text=>text.replaceAll('\r\n','\n')
const put = (file,data)=>{
  const dest = path.join(source,file)
  generated.add(file)
  if(check){
    assert(fs.existsSync(dest) && normalize(fs.readFileSync(dest,'utf8'))===normalize(data), 'Regenerate Pulsar/'+file)
  } else {
    fs.mkdirSync(source,{recursive:true})
    fs.writeFileSync(dest,normalize(data))
  }
}
const esc = t=>t.replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;')
const read = file=>fs.readFileSync(path.join(work,file),'utf8')
const project = read('Plugin/'+name+'.csproj')
const dirs = ['Plugin','Pulsar']
const files = dir=>fs.readdirSync(path.join(work,dir)).filter(f=>f.endsWith('.cs'))
const assets=[]
const imports=['System','System.Collections.Generic','System.IO','System.Linq','System.Net.Http','System.Threading','System.Threading.Tasks']
put('Imports.cs',imports.map(n=>'global using '+n+';').join('\n')+'\n')
for(const dir of dirs){
  assert(!/Checks|tests|tools|obj|bin/i.test(dir))
  assert(files(dir).length>0,'Missing sources '+dir)
}

// Pulsar matches ZIP entry prefixes. Require a directory boundary to exclude sibling .Checks projects.
for (let i=0;i<dirs.length;i++) dirs[i]+='/'
for(const file of files('Pulsar'))assert(generated.has(file),'Remove stale Pulsar/'+file)
if(process.argv.includes('--descriptor')){
  const git = (...args)=>execFileSync('git',args,{cwd:work,encoding:'utf8'}).trim()
  assert.equal(path.resolve(git('rev-parse','--show-toplevel')),work,'Run this in a standalone clone')
  assert.equal(git('status','--porcelain','--',...dirs),'','Commit source changes before pinning a revision')
  const commit=git('rev-parse','HEAD')
  const xml=[
    '<?xml version="1.0" encoding="utf-8"?>',
    '<PluginData xmlns:xsd="http://www.w3.org/2001/XMLSchema" xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance" xsi:type="GitHubPlugin">',
    '  <Id>'+id+'</Id>','  <RepoId>'+repo+'</RepoId>','  <FriendlyName>'+name+'</FriendlyName>',
    '  <Author>haxwagon</Author>','  <Tooltip>'+esc(tooltip)+'</Tooltip>',
    '  <Description>'+esc(tooltip+' '+content+' Single-player test build for Windows. Use a copy of your world.')+'</Description>',
    '  <Platforms>Windows</Platforms>',
    '  <SourceDirectories>',...dirs.map(d=>'    <Directory>'+esc(d)+'</Directory>'),'  </SourceDirectories>',
    '  <Hidden>false</Hidden>','  <Commit>'+commit+'</Commit>','</PluginData>',''
  ].join('\n')
  fs.writeFileSync(path.join(work,name+'.xml'),xml)
}
console.log(JSON.stringify({name,repo,id,dirs,assets:assets.length}))
