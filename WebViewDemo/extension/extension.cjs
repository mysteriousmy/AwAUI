const { randomBytes } = require('node:crypto');
const vscode = require('vscode');

exports.activate = context => {
    context.subscriptions.push(vscode.commands.registerCommand('awaui.openLocalWebview', () => {
        const panel = vscode.window.createWebviewPanel(
            'awaui.localweb', 'WPE WebKit', vscode.ViewColumn.One, {
                enableScripts: true, retainContextWhenHidden: true, localResourceRoots: [context.extensionUri]
            });
        const source = panel.webview.asWebviewUri(vscode.Uri.joinPath(context.extensionUri, 'content.js'));
        const nonce = randomBytes(16).toString('hex');
        const subscription = panel.webview.onDidReceiveMessage(data => {
            if (data?.type === 'ready') panel.webview.postMessage({ type: 'connected' });
            if (data?.type === 'send' && typeof data.text === 'string')
                panel.webview.postMessage({ type: 'reply', text: data.text.slice(0, 200) });
        });
        panel.onDidDispose(() => subscription.dispose());
        panel.webview.html = `<!doctype html>
<html lang="zh-Hans">
<head>
<meta charset="utf-8">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; script-src 'nonce-NONCE'; style-src 'nonce-NONCE'">
<style nonce="NONCE">
    * { box-sizing: border-box }
    body { background: #101b2b; color: #f7fafc; font: 16px system-ui,sans-serif; margin: 0; padding: clamp(24px, 5vw, 76px) 32px }
    main { max-width: 760px; margin: auto; min-height: 110vh }
    header { font-weight: 700; font-size: 14px; letter-spacing: .15em; color: #75edd3 }
    h1 { font-size: clamp(27px, 5vw, 49px); margin: 18px 0 8px; letter-spacing: -.03em }
    p { line-height: 1.6; color: #c2cfde; margin: 12px 0 0 }
    form { display: flex; flex-wrap: wrap; gap: 12px; margin-top: 32px; padding-top: 28px; border-top: 1px solid #33465c }
    input, button { font: inherit; padding: 12px 18px; border-radius: 9px; border: 1px solid #46627f }
    input { flex: 1 0 auto; min-width: 0; color: #fff; background: #182a3e }
    input::placeholder { color: #9cb0c7 }
    input:focus-visible,button:focus-visible { outline: 2px solid #74e9cd; outline-offset: 2px }
    button { background: #75e9cc; color: #102435; cursor: pointer; font-weight: 600; border-color: transparent }
    button:hover { background: #abfae3 }
    button:active { transform: translateY(1px) }
    #reply { display:block; color: #79e6ce; margin: 14px 0 30px; overflow-wrap: anywhere }
    section { background: #1b2d43; padding: 26px 28px; border-radius: 14px; border: 1px solid #354c66 }
    section p { margin: 0; font-size: 14px }
    #pause { background: transparent; color: #dfeaf8; border-color: #4c6681; font-size: 14px; font-weight: 400; padding: 7px 13px }
    #pause:hover { background: #2d435d }
    .row { display:flex; align-items:center; justify-content:space-between; flex-wrap:wrap; gap:8px }
    output { font-weight: 600; font-variant-numeric: tabular-nums }
    svg { width: 100%; display: block; margin: 14px 0 10px }
    small { display: block; color:#95aac4; margin:24px 0 12px; font-size:14px; line-height:1.7 }
</style>
</head>
<body>
<main>
    <header>AWA.CODE &nbsp;/&nbsp; LOCAL WEBVIEW</header>
    <h1>Wayland &amp; WPE WebKit</h1>
    <p>在网页里输入文字，发送给本地扩展。扩展收到后会把原文传回来。</p>
    <form><input id="value" placeholder="试试中文输入或粘贴" aria-label="发送的文字" maxlength="200" autocomplete="off" required>
        <button>发送到扩展</button></form>
    <output id="reply" aria-live="polite">连接扩展中…</output>
    <section>
        <div class="row"><strong>网页动画</strong><button id="pause" type="button">暂停</button></div>
        <svg viewBox="0 0 680 70" aria-hidden="true">
            <path d="M12 35 H668" stroke="#506882" stroke-width="2"/>
            <path d="M12 27 V43 M176 29 V41 M340 27 V43 M504 29 V41 M668 27 V43" stroke="#7790ac" stroke-width="2"/>
            <circle id="ball" cx="12" cy="35" r="11" fill="#75e9cc"/>
        </svg>
        <div class="row"><p id="scale"></p><output id="fps">正在采样…</output></div>
    </section>
    <small>计数取自 requestAnimationFrame 回调。移动到另一台显示器或切换标签，可以观察缩放和动画变化。</small>
</main>
<script nonce="NONCE" src="SCRIPTURL"></script>
</body>
</html>`.replaceAll('NONCE', nonce).replace('SCRIPTURL', source.toString());
    }));
};
