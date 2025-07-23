import React from 'react';
import ReactDOM from 'react-dom/client';
import Editor from '@monaco-editor/react';
import * as CILJS from '../../CilJs.Runtime/Runtime';

(window as any).CILJS = CILJS; 
let corlibLoaded = false;
let corlibname = './public/corlib.js';

const initialCode = `
using System;
public class Program
{
    public static void Main()
    {
        Console.WriteLine("Hello World");
    }
}
`;

export function TranspileView() {

    const [programText, setProgramText] = React.useState(initialCode);
    const [programOutput, setProgramOutput] = React.useState('');

    async function handleTranspile() {

        const response = await fetch('/transpile', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json'
            },
            body: JSON.stringify({ programText })
        });

        if (!response.ok) {
            throw new Error('Network response was not ok');
        }

        const data = await response.json();
        setProgramOutput(data.result || data.errors.join('\n'));
    }

    async function runOutput() {
        if (!corlibLoaded) {
            corlibLoaded = true;
            // Load the corlib.js module dynamically
            // This is necessary to ensure that the CILJS runtime is available
            // when we run the transpiled JavaScript code.
            await import(corlibname);
        }
        const dataUrl = URL.createObjectURL(new Blob([programOutput], { type: 'application/javascript' }));
        const asm = (await import(dataUrl)).default;
        if (asm.entryPoint && typeof asm.entryPoint === 'function') {
            // Call the entry point of the transpiled program
            asm.entryPoint();
        }
    }

    const handleEditorChange = (value: string | undefined) => {
        setProgramText(value || '');
    };

    return (
        <div className="transpile-view">
            <div className="editor-container">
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
            </div>
            <div style={{ display: 'flex', flexDirection: 'column', gap: 10, marginTop: '10px' }}>
                <button
                    onClick={handleTranspile}
                    className="transpile-button"
                    title="Transpile the C# code to JavaScript"
                >
                    →
                </button>
                <button
                    onClick={runOutput}
                    className="run-button"
                    title="Run the transpiled JavaScript code"
                >
                    ▶
                </button>
            </div>
            <div className="editor-container">
                <Editor
                    height="100%"
                    defaultLanguage="javascript"
                    value={programOutput}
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
        </div>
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
                    <p>To get started, write your C# code in the editor below and click the arrow button to transpile it to JavaScript.</p>
                </div>
            </header>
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