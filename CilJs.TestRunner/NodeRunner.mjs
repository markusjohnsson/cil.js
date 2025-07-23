
import process from 'process';
import { EOL } from 'os';

import * as CILJS from '../CilJs.Runtime/lib/Runtime.js';
import './corlib.ciljs.js';
import './program.js';

function runScript() {
    var result = CILJS.entryPoint();
    process.exit(result);
}

CILJS.setConsoleWriter(function (managedString) {
    process.stdout.write(managedString.jsstr + EOL);
});

runScript();
