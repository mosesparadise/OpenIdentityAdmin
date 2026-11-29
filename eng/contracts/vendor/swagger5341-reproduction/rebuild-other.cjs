const fs = require('node:fs');
process.chdir('/tmp/swagger-independent/source');
const target = process.argv[2];
if (!['standalone','stylesheets','core'].includes(target)) throw Error('Invalid build target');
process.env.NODE_ENV='production';process.env.BABEL_ENV='production';
process.env.BROWSERSLIST_ENV='browser-production';process.env.REACT_APP_VERSION='5.34.1';
const webpack=require('./source/node_modules/webpack');
const config=require('./source/webpack/'+target+'.js');
for(const p of config.plugins||[]) if(p.constructor.name==='DefinePlugin' && p.definitions.buildInfo) {
  p.definitions.buildInfo=JSON.stringify({PACKAGE_VERSION:'5.34.1',GIT_COMMIT:'g2d2d0b07',GIT_DIRTY:true,BUILD_TIME:'Fri, 30 Oct 2026 13:30:35 GMT'});
}
config.output.path='/tmp/swagger-independent/rebuilt-'+target;
const compiler=webpack(config);compiler.run((err,stats)=>{
 if(err){console.error(err.message);process.exitCode=1;compiler.close(()=>{});return;}
 fs.writeFileSync('/tmp/swagger-independent/stats-'+target+'.json',JSON.stringify(stats.toJson({all:true,source:false})));
 console.log(stats.toString({all:false,errors:true,warnings:true,assets:true,timings:true}));
 if(stats.hasErrors())process.exitCode=1;
 // Exact documented upstream build-stylesheets post-processing, not a diff-driven patch.
 if(target==='stylesheets'&&!stats.hasErrors()){
  const file=config.output.path+'/swagger-ui.css';fs.writeFileSync(file,fs.readFileSync(file,'utf8').replace(/\*zoom/g,'zoom'));
 }
 compiler.close(error=>{if(error){console.error(error.message);process.exitCode=1;}});
});
