const wave = document.querySelector('#wave');
for (let i = 0; i < 48; i++) {
  const line = document.createElementNS(wave.namespaceURI, 'path');
  const y = i * 3.2;
  line.setAttribute('d', `M-20 ${212-y} C140 ${-140+y*2.7} 195 ${525-y*2.6} 510 182
    M930 160 C1210 ${-150+y*2.7} 1230 ${545-y*2.6} 1460 ${143+y}`);
  line.setAttribute('fill', 'none');
  line.setAttribute('stroke', '#dedee5');
  line.setAttribute('stroke-opacity', .19 + i / 160);
  line.setAttribute('stroke-width', '.85');
  wave.append(line);
}

const zoom = document.querySelector('#zoom');
const preview = zoom.querySelector('img');
const buttons = document.querySelectorAll('.switch button');
for (const button of buttons) {
  button.addEventListener('click', () => {
    for (const item of buttons) item.setAttribute('aria-pressed', String(item === button));
    preview.src = zoom.href = button.dataset.file;
    preview.alt = 'JIT PULSE ' + button.textContent;
  });
}

const dialog = document.querySelector('dialog');
zoom.addEventListener('click', event => {
  if (!dialog.showModal || event.ctrlKey || event.metaKey) return;
  event.preventDefault();
  const full = dialog.querySelector('img');
  full.src = preview.src;
  full.alt = preview.alt;
  dialog.showModal();
  dialog.scrollLeft = 0;
});
dialog.addEventListener('click', event => {
  if (event.target !== dialog.querySelector('img')) dialog.close();
});
