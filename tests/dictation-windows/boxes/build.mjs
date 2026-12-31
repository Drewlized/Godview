import {build} from 'esbuild';
await build({entryPoints:['page.js'],bundle:true,minify:true,define:{'process.env.NODE_ENV':'"production"'},outfile:'boxes.js'});
