/* @ds-bundle: {"format":4,"namespace":"Divo","components":[{"name":"Logo"},{"name":"Button"},{"name":"Field"},{"name":"Input"},{"name":"StatusTag"},{"name":"Money"},{"name":"Metric"},{"name":"Panel"},{"name":"HouseMenu"},{"name":"Check"},{"name":"HouseTheme"}]} */
(function () {
  if (!window.React) { return; } // the static previews and bundle.css still work without React
  var h = window.React.createElement;
  function cx() { return Array.prototype.filter.call(arguments, Boolean).join(' '); }

  var THEMES = {
    ameixa: { primary: '#5B2E91', hover: '#4A2478', soft: '#F3EDFC', menu: '#241634', accent: '#FFB547' },
    royal: { primary: '#2340B8', hover: '#1B3496', soft: '#E4EEFF', menu: '#121B45', accent: '#8DB6FF' },
    bebe: { primary: '#233A8F', hover: '#1B2E73', soft: '#EAF3FF', menu: '#2F4F86', accent: '#B7A3F3' },
    terracota: { primary: '#B4462B', hover: '#963A23', soft: '#FBEDE8', menu: '#2A1712', accent: '#F2B48A' },
    vinho: { primary: '#8C1D40', hover: '#741834', soft: '#FAE8EE', menu: '#240C15', accent: '#E8A0B4' },
    grafite: { primary: '#3F4A5A', hover: '#333C49', soft: '#EEF1F5', menu: '#161A20', accent: '#A9B4C4' }
  };

  function Logo(props) {
    var variant = props.variant || 'full';
    var cls = cx('dv-logo', props.dark && 'dv-logo--dark', variant === 'mono' && 'dv-logo--mono', props.className);
    if (variant === 'full') {
      return h('svg', { className: cls, viewBox: '0 0 208 104', role: 'img', 'aria-label': 'Divo', style: props.style },
        h('g', { className: 'l', fill: 'none', strokeWidth: 12, strokeLinecap: 'round', strokeLinejoin: 'round' },
          h('circle', { cx: 32, cy: 68, r: 18 }), h('path', { d: 'M50 12v74' }), h('path', { d: 'M76 50v36' }), h('path', { d: 'M94 50l20 36 20-36' })),
        h('circle', { className: 'd', cx: 76, cy: 24, r: 7 }),
        h('circle', { className: 'b', cx: 179, cy: 68, r: 18, fill: 'none', strokeWidth: 10 }),
        h('circle', { className: 'f', cx: 165, cy: 68, r: 18, fill: 'none', strokeWidth: 11 }));
    }
    return h('svg', { className: cls, viewBox: '0 0 64 64', role: 'img', 'aria-label': 'Divo', style: props.style },
      h('circle', { className: 'b', cx: 37, cy: 32, r: 15, fill: 'none', strokeWidth: 8 }),
      h('circle', { className: 'f', cx: 26, cy: 32, r: 15, fill: 'none', strokeWidth: 9 }));
  }

  function Button(props) {
    return h('button', {
      type: props.type || 'button', disabled: props.disabled, onClick: props.onClick,
      className: cx('dv-btn', 'dv-btn--' + (props.variant || 'secondary'), props.size === 'small' && 'dv-btn--small', props.className)
    }, props.children);
  }

  var fieldIds = 0;
  function Field(props) {
    var id = props.id || 'dv-field-' + (++fieldIds);
    var child = props.children ? window.React.cloneElement(props.children, { id: id, 'aria-invalid': props.error ? 'true' : undefined }) : null;
    return h('div', { className: cx('dv-field', props.className) },
      h('label', { className: 'dv-field__label', htmlFor: id }, props.label),
      child,
      props.error ? h('span', { className: 'dv-field__error', role: 'alert' }, props.error)
        : props.hint ? h('span', { className: 'dv-field__hint' }, props.hint) : null);
  }

  function Input(props) {
    var rest = Object.assign({}, props); delete rest.className;
    return h('input', Object.assign({ className: cx('dv-input', props.className) }, rest));
  }

  var STATUS = { paid: ['paid', 'Pago'], owing: ['owing', 'Em aberto'], refund: ['refund', 'Recebe'], open: ['neutral', 'Aberto'], published: ['neutral', 'Publicado'], closed: ['paid', 'Fechado'] };
  function StatusTag(props) {
    var s = STATUS[props.status] || STATUS.open;
    return h('span', { className: 'dv-tag dv-tag--' + s[0] }, props.children || s[1]);
  }

  var brl = new Intl.NumberFormat('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
  function Money(props) {
    var v = Number(props.value) || 0;
    var text = (v < 0 ? '− ' : '') + 'R$ ' + brl.format(Math.abs(v));
    return h('span', { className: cx('dv-money', props.tone && 'dv-money--' + props.tone, props.className) }, text);
  }

  function Metric(props) {
    return h('div', { className: 'dv-metric' },
      h('span', { className: 'dv-metric__label' }, props.label),
      h('span', { className: cx('dv-metric__value', props.tone && 'dv-money--' + props.tone) }, props.value));
  }

  function Panel(props) {
    return h('section', { className: cx('dv-panel', props.className) },
      (props.title || props.actions) ? h('div', { className: 'dv-panel__head' },
        h('div', null, props.title ? h('h2', { className: 'dv-panel__title' }, props.title) : null,
          props.description ? h('p', { className: 'dv-panel__desc' }, props.description) : null),
        props.actions ? h('div', { className: 'dv-panel__actions' }, props.actions) : null) : null,
      props.children);
  }

  function HouseMenu(props) {
    var items = props.items || [];
    return h('nav', { className: 'dv-menu', 'aria-label': 'Menu da casa' },
      h('div', { className: 'dv-menu__house' },
        h('span', { className: 'dv-menu__mark', 'aria-hidden': 'true' }, (props.houseName || 'D').charAt(0).toUpperCase()),
        props.houseName),
      items.map(function (item) {
        return h('a', { key: item, href: '#', className: 'dv-menu__item', 'aria-current': item === props.active ? 'page' : undefined, onClick: function (e) { e.preventDefault(); props.onSelect && props.onSelect(item); } }, item);
      }),
      h('div', { className: 'dv-menu__foot' }, h(Logo, { variant: 'mono' }), 'feito com Divo'));
  }

  function Check(props) {
    var size = props.size || 32;
    return h('span', { className: cx('dv-check', props.done && 'dv-check--done'), style: { width: size, height: size }, role: 'img', 'aria-label': props.label || 'Tudo certo' },
      h('svg', { viewBox: '0 0 24 24', fill: 'none', stroke: 'currentColor', strokeWidth: 3, strokeLinecap: 'round', strokeLinejoin: 'round' },
        h('path', { d: 'M5 12.5l4.5 4.5L19 7' })));
  }

  function HouseTheme(props) {
    var t = THEMES[props.theme] || THEMES.ameixa;
    var style = { '--dv-brand': t.primary, '--dv-brand-hover': t.hover, '--dv-brand-soft': t.soft, '--dv-menu': t.menu, '--dv-accent': t.accent, '--dv-on-brand': '#fff' };
    return h('div', { className: cx('dv', props.className), style: style }, props.children);
  }

  window.Divo = { Logo: Logo, Button: Button, Field: Field, Input: Input, StatusTag: StatusTag, Money: Money, Metric: Metric, Panel: Panel, HouseMenu: HouseMenu, Check: Check, HouseTheme: HouseTheme, themes: THEMES };
})();
