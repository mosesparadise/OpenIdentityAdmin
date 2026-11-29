import json,hashlib,base64,tarfile,io,urllib.request,urllib.parse,sys,zipfile
from pathlib import Path
from collections import defaultdict
P=Path('/tmp/swagger-independent');R=P/'source';target=sys.argv[1] if len(sys.argv)>1 else 'bundle';asset={'bundle':'swagger-ui-bundle.js','standalone':'swagger-ui-standalone-preset.js','core':'swagger-ui.js'}[target];statsfile=P/('rebuilt-stats.json' if target=='bundle' else 'stats-'+target+'.json');rebuilt=P/('rebuilt' if target=='bundle' else 'rebuilt-'+target)/asset;stats=json.loads(statsfile.read_bytes());lock=json.loads((R/'package-lock.json').read_bytes())['packages'];installed=json.loads((R/'node_modules/.package-lock.json').read_bytes())['packages'];keys=sorted((k for k in lock if k),key=len,reverse=True)
sha=lambda b:hashlib.sha256(b).hexdigest()
modules=[];filtered=[]
def walk(items):
 for m in items:
  if any(m.get(k) for k in ['filteredChildren','filteredModules']):filtered.append(m.get('name'))
  if m.get('identifier'):modules.append(m)
  walk(m.get('children',[]));walk(m.get('modules',[]))
for chunk in stats['chunks']:
 if asset in chunk['files']:walk(chunk['modules'])
assert not filtered and len(modules)==len({m['identifier'] for m in modules})
instances={};first=[];generated=[];unresolved=[]
for m in modules:
 resource=m.get('nameForCondition')
 if not resource:
  generated.append({'identifier':m['identifier'],'name':m.get('name'),'type':m.get('moduleType')});continue
 path=Path(resource);rel=path.relative_to(R).as_posix();key=next((k for k in keys if rel.startswith(k+'/')),None)
 if not key:
  if not rel.startswith(('src/','node_modules/')):unresolved.append(rel)
  elif rel.startswith('node_modules/'):unresolved.append(rel)
  else:first.append({'path':rel,'sha256':sha(path.read_bytes())})
  continue
 pkg=json.loads((R/key/'package.json').read_bytes());entry=lock[key];assert pkg['version']==entry['version']
 fetched=installed[key];assert fetched['version']==entry['version']
 row=instances.setdefault(key,{'name':pkg['name'],'version':pkg['version'],'path':str(R/key),'lockPath':key,'lockIntegrity':entry.get('integrity'),'installedIntegrity':fetched.get('integrity'),'resolved':fetched.get('resolved'),'license':pkg.get('license'),'modules':{}})
 row['modules'][rel[len(key)+1:]]=sha(path.read_bytes())
assert not unresolved
for key,row in instances.items():
 if not row['installedIntegrity']:
  metapath=P/'component-registry'/((row['name']+'@'+row['version']).replace('/','_')+'.json');metapath.parent.mkdir(exist_ok=True)
  if not metapath.exists():metapath.write_bytes(urllib.request.urlopen('https://registry.npmjs.org/'+urllib.parse.quote(row['name'],safe='@')+'/'+row['version'],timeout=20).read())
  registry=json.loads(metapath.read_bytes());assert registry['name']==row['name'] and registry['version']==row['version']
  row['installedIntegrity']=registry['dist']['integrity'];row['resolved']=registry['dist']['tarball'];row['integrityBasis']='Current registry metadata for exact upstream-lock version; original lock omits SRI.'
 else:row['integrityBasis']='Original/installed lock SRI.'
 integrity=row['lockIntegrity'] or row['installedIntegrity'];algorithm,encoded=integrity.split('-',1);digest=base64.b64decode(encoded).hex();cache=P/'npm-cache/_cacache/content-v2'/algorithm/digest[:2]/digest[2:4]/digest[4:];blob=cache.read_bytes();assert base64.b64encode(hashlib.new(algorithm,blob).digest()).decode()==encoded
 row['tarballSha256']=sha(blob)
 with tarfile.open(fileobj=io.BytesIO(blob),mode='r:gz') as t:
  members={m.name.removeprefix('package/'):m for m in t.getmembers()}
  for rel,d in row['modules'].items():assert sha(t.extractfile(members[rel]).read())==d,(key,rel)
 row['verifiedModuleInputCount']=len(row['modules'])
with zipfile.ZipFile(P/'original-dist.zip') as z:original=z.read(asset)
result={'asset':asset,'assetSha256':sha(rebuilt.read_bytes()),'byteIdenticalToOriginal':rebuilt.read_bytes()==original,'statsSha256':sha(statsfile.read_bytes()),'lockSha256':sha((R/'package-lock.json').read_bytes()),'emittedChunkModuleRecords':len(modules),'packageInstances':len(instances),'distinctPackageNames':len({x['name'] for x in instances.values()}),'thirdPartyInputFilesVerifiedAgainstLockedTarballs':sum(x['verifiedModuleInputCount'] for x in instances.values()),'packages':list(instances.values()),'firstPartyFiles':list({r['path']:r for r in first}.values()),'generatedModules':generated,'unresolvedResources':unresolved,'filteredModuleRecords':filtered,'limits':['Emitted-chunk and concatenated-module build provenance, not advisory or license clearance.','Partially tree-shaken modules remain conservatively represented.','Webpack runtime/ignored util shims are generated code; build tools are recorded separately from third-party source instances.','External-module declarations contain no bundled implementation; their host dependencies are recorded separately.','No published stale source map is used for this inventory.']}
assert result['byteIdenticalToOriginal']
(P/('swagger-'+target+'-component-inventory.json')).write_text(json.dumps(result,indent=2)+'\n');print(json.dumps({k:v for k,v in result.items() if k not in ['packages','firstPartyFiles','generatedModules','limits']}));print('generated',generated)
