// Isolated diagnostic build. The four volatile banner fields are fixed to the
// already-observed original artifact; no generated JS is post-processed.
const fs = require('node:fs');
const path = require('node:path');
process.chdir('/tmp/swagger-independent/source');
process.env.NODE_ENV = 'production';
process.env.BABEL_ENV = 'production';
process.env.BROWSERSLIST_ENV = 'isomorphic-production';
process.env.REACT_APP_VERSION = '5.34.1';
const webpack = require('./source/node_modules/webpack');
const config = require('./source/webpack/bundle.js');
const originalMetadata = {
  PACKAGE_VERSION: '5.34.1', GIT_COMMIT: 'g2d2d0b07', GIT_DIRTY: true,
  BUILD_TIME: 'Fri, 30 Oct 2026 13:30:35 GMT'
};
const definitions = config.plugins.filter(p => p.constructor.name === 'DefinePlugin');
if (definitions.length !== 1 || !('buildInfo' in definitions[0].definitions)) throw Error('Unexpected metadata plugin');
definitions[0].definitions.buildInfo = JSON.stringify(originalMetadata);
config.output.path = '/tmp/swagger-independent/rebuilt';
fs.writeFileSync('/tmp/swagger-independent/rebuild-inputs.json', JSON.stringify({
  source: '2d2d0b07b87beb4de38f99c6fcc813383e3f4dd9',
  originalMetadata, node: process.version,
  environments: {NODE_ENV: process.env.NODE_ENV, BABEL_ENV: process.env.BABEL_ENV, BROWSERSLIST_ENV: process.env.BROWSERSLIST_ENV},
  sourceMaps: config.devtool,
  differenceFromUpstreamCommand: 'Direct webpack API; original metadata fields fixed and output moved to isolated scratch. Full stats are emitted after compilation without changing product configuration.'
}, null, 2));
const compiler = webpack(config);
compiler.run((error, stats) => {
  if (error) { console.error(error.message); process.exitCode = 1; compiler.close(() => {}); return; }
  const result = stats.toJson({all: true, source: false});
  fs.writeFileSync('/tmp/swagger-independent/rebuilt-stats.json', JSON.stringify(result));
  console.log(stats.toString({all: false, errors: true, warnings: true, assets: true, timings: true}));
  if (stats.hasErrors()) process.exitCode = 1;
  compiler.close(error => { if(error) {console.error(error.message);process.exitCode=1;} });
});
