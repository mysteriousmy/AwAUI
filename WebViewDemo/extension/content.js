const vscode = acquireVsCodeApi();
const byId = id => document.getElementById(id);
const ball = byId('ball');
const fps = byId('fps');
let running = !matchMedia('(prefers-reduced-motion: reduce)').matches;
let frame = 0;
let start = 0;
let count = 0;

function animate(now) {
    ball.setAttribute('cx', 340 - 328 * Math.cos(now * Math.PI / 1890));
    if (!start) start = now;
    else count++;
    const elapsed = now - start;
    if (elapsed >= 1000) {
        fps.textContent = '动画回调  ' + Math.round(count * 1000 / elapsed) + ' 次/秒';
        start = now;
        count = 0;
    }
    frame = requestAnimationFrame(animate);
}
function update() {
    byId('scale').textContent = '视口 ' + innerWidth + ' × ' + innerHeight + '　缩放 ' + Math.round(devicePixelRatio * 100) + '%';
    count = start = 0;
}
function render() {
    cancelAnimationFrame(frame);
    byId('pause').textContent = running ? '暂停' : '继续';
    fps.textContent = running ? '正在采样…' : '已暂停';
    update();
    if (running && !document.hidden) frame = requestAnimationFrame(animate);
}
byId('pause').onclick = () => { running = !running; render(); };
document.querySelector('form').onsubmit = event => {
    event.preventDefault();
    vscode.postMessage({ type: 'send', text: byId('value').value });
};
addEventListener('message', event => {
    if (event.data.type === 'connected') byId('reply').textContent = '已连接本地扩展';
    if (event.data.type === 'reply') byId('reply').textContent = '扩展回传　' + event.data.text;
});
addEventListener('resize', update);
document.addEventListener('visibilitychange', render);
render();
vscode.postMessage({ type: 'ready' });
