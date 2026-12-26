// Crop the real widget strip to each sample. No network measurements run here.
const layouts = [
  [36, 224, 'Stacked shows both speeds on separate lines.'],
  [340, 456, 'Inline puts both speeds on one line.'],
  [876, 168, 'Compact shortens the units to save space.'],
  [1124, 308, 'Bars adds an activity meter for each speed.']
];
const controls = document.getElementById('layouts');
const buttons = Array.from(controls.querySelectorAll('button'));
const meter = document.querySelector('.meter');
const caption = document.getElementById('caption');
buttons.forEach((button, index) => {
  button.addEventListener('click', () => {
    const [left, width, description] = layouts[index];
    meter.style.setProperty('--offset', left);
    meter.style.setProperty('--width', width);
    buttons.forEach(item => item.setAttribute('aria-pressed', String(item === button)));
    caption.textContent = description;
  });
});
controls.hidden = false;
const toggle = document.getElementById('toggle');
const dashboard = document.getElementById('dashboard');
toggle.disabled = false;
document.getElementById('hint').hidden = false;
toggle.addEventListener('click', () => {
  const open = toggle.getAttribute('aria-expanded') !== 'true';
  toggle.setAttribute('aria-expanded', String(open));
  dashboard.setAttribute('aria-hidden', String(!open));
});
