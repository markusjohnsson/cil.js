import React, { useEffect, useState } from 'react';
import ReactDOM from 'react-dom/client';
import Editor from '@monaco-editor/react';
import * as CILJS from '../../CilJs.Runtime/Runtime';
import { samples } from './samples';

(window as any).CILJS = CILJS;
let corlibLoaded = false;
let corlibname = './public/corlib.js?url';

type CompileSettings = {
    flatExpressions: boolean;
    ilComments: boolean;
}

export function TranspileView() {

    const [programText, setProgramText] = useState(samples[0].programText);
    const [transpiledCode, setTranspiledCode] = useState('');
    const [consoleOutput, setConsoleOutput] = useState<string[]>([]);
    const [displayConsole, setDisplayConsole] = useState(false);
    const [settingsPanelOpen, setSettingsPanelOpen] = useState(false);
    const [transpileSettings, setTranspileSettings] = useState<CompileSettings>({
        flatExpressions: false,
        ilComments: true
    });

    useEffect(
        () => {
            CILJS.setConsoleWriter(
                (message: CILJS.CilJsString) => {
                    console.log(message.jsstr);
                    setConsoleOutput((prev) => [...prev, message.jsstr]);
                }
            );
        },
        []);

    async function handleTranspile() {

        asmRef.current = null; // Reset the assembly reference

        const response = await fetch('/transpile', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            },
            body: JSON.stringify({ programText, settings: transpileSettings })
        });

        if (!response.ok) {
            throw new Error('Network response was not ok');
        }

        const data = await response.json();
        setTranspiledCode(data.result || "");
        setConsoleOutput(data.errors || []);
        setDisplayConsole(!data.result && data.errors?.length > 0);
    }

    const asmRef = React.useRef<CILJS.CilJsAssembly | null>(null);

    async function runOutput() {
        if (!transpiledCode) {
            console.error('No transpiled code to run.');
            return;
        }
        if (!asmRef.current) {
            
            if (!corlibLoaded) {
                corlibLoaded = true;
                // Load the corlib.js module dynamically
                // This is necessary to ensure that the CILJS runtime is available
                // when we run the transpiled JavaScript code.
                await import(/* @vite-ignore */ corlibname);
            }
            const dataUrl = URL.createObjectURL(new Blob([transpiledCode], { type: 'application/javascript' }));
            const asm = (await import(/* @vite-ignore */ dataUrl)).default as CILJS.CilJsAssembly;
            asmRef.current = asm;
        }
        
        const asm = asmRef.current;
        if (asm.entryPoint && typeof asm.entryPoint === 'function') {
            // Call the entry point of the transpiled program
            asm.entryPoint();
        }
        setDisplayConsole(true);
    }

    const handleEditorChange = (value: string | undefined) => {
        setProgramText(value || '');
    };

    return (
        <div className="transpile-view">
            <div className="editor-container">
                <div
                    className="editor-toolbar"
                >
                    <select
                        onChange={e => {
                            const selectedSample = samples.find(s => s.name === e.target.value);
                            if (selectedSample) {
                                setProgramText(selectedSample.programText);
                            }
                        }}
                    >
                        {
                            samples.map(s => <option key={s.name} value={s.name}>{s.name}</option>)
                        }
                    </select>
                </div>
                <Editor
                    height="100%"
                    defaultLanguage="csharp"
                    value={programText}
                    onChange={handleEditorChange}
                    theme="vs-dark"
                    options={{
                        minimap: { enabled: false },
                        fontSize: 14,
                        wordWrap: 'on',
                        automaticLayout: true,
                        scrollBeyondLastLine: false,
                        renderLineHighlight: 'line',
                        selectOnLineNumbers: true,
                        roundedSelection: false,
                        readOnly: false,
                        cursorStyle: 'line',
                    }}
                />
                {
                    settingsPanelOpen &&
                    <div className="settings-panel">
                        <h3>Transpile Settings</h3>
                        <label>
                            <input
                                type="checkbox"
                                checked={transpileSettings.flatExpressions}
                                onChange={(e) => setTranspileSettings({ ...transpileSettings, flatExpressions: e.target.checked })}
                            />
                            Flat Expressions
                        </label>
                        <label>
                            <input
                                type="checkbox"
                                checked={transpileSettings.ilComments}
                                onChange={(e) => setTranspileSettings({ ...transpileSettings, ilComments: e.target.checked })}
                            />
                            IL Comments
                        </label>
                    </div>
                }
            </div>
            <div className="button-bar">
                <button
                    onClick={() => setSettingsPanelOpen(s => !s)}
                    title="Transpile settings"
                >
                    ⚙︎
                </button>
                <button
                    onClick={handleTranspile}
                    className="transpile-button"
                    title="Transpile the C# code to JavaScript"
                >
                    ⭑
                </button>
                <button
                    onClick={runOutput}
                    className="run-button"
                    title="Run the transpiled JavaScript code in browser"
                >
                    ▶
                </button>
            </div>
            <div className="editor-container">
                <div
                    className="console-toggle"
                    title="Toggle between console output and transpiled code"
                >
                    <label>
                        <input
                            type="radio"
                            checked={displayConsole}
                            onChange={(e) => setDisplayConsole(e.target.checked)}
                        />
                        Console
                    </label>
                    <label>
                        <input
                            type="radio"
                            checked={!displayConsole}
                            onChange={(e) => setDisplayConsole(!e.target.checked)}
                        />
                        Transpiled Code
                    </label>
                </div>
                <Editor
                    height="100%"
                    defaultLanguage={displayConsole ? 'console' : 'javascript'}
                    value={displayConsole ? consoleOutput.join('\n') : transpiledCode}
                    theme="vs-dark"
                    options={{
                        minimap: { enabled: false },
                        fontSize: 14,
                        wordWrap: 'on',
                        automaticLayout: true,
                        scrollBeyondLastLine: false,
                        renderLineHighlight: 'line',
                        selectOnLineNumbers: true,
                        roundedSelection: false,
                        readOnly: true,
                        cursorStyle: 'line',
                    }}
                />
            </div>
        </div >
    );
}
export function App() {

    return (
        <div className="app">
            <header className="app-header">
                <img
                    src="./logo.svg"
                    alt="CIL.JS"
                />
                <div className="app-header-content">
                    <p>This is a simple interactive environment for cil.js.</p>
                    <p>To get started, write your C# code in the editor below and click the ⭑ button to transpile it to JavaScript.</p>
                </div>
            </header>
            <div id="user-program-root"></div>
            <TranspileView />
        </div>
    );
}

const rootElement = document.getElementById('root');
if (rootElement) {
    const root = ReactDOM.createRoot(rootElement);
    root.render(
        <React.StrictMode>
            <App />
        </React.StrictMode>
    );
} else {
    console.error('Root element not found. Ensure there is an element with id "root"');
}