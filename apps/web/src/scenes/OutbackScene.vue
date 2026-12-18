<script setup lang="ts">
/**
 * The sign-in scene: an outback lease at sunset. A pumpjack nods with real crank-and-beam motion, a tanker
 * collects oil from the tank battery, the flare flickers, galahs cross the sky and a kangaroo with her joey
 * hops through the foreground. Plain SVG moved by GSAP: no WebGL, sharp at any size.
 * `pace` speeds everything up: 1 at rest, higher while the person types or signs in.
 */
import { onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { gsap } from 'gsap'
import { MotionPathPlugin } from 'gsap/MotionPathPlugin'

gsap.registerPlugin(MotionPathPlugin)

const props = withDefaults(defineProps<{ pace?: number }>(), { pace: 1 })

const root = ref<SVGSVGElement>()
const beam = ref<SVGGElement>()
const crank = ref<SVGGElement>()
const pitman = ref<SVGLineElement>()
const bridle = ref<SVGLineElement>()
const rod = ref<SVGLineElement>()
const carrier = ref<SVGRectElement>()

// Pumpjack geometry, in scene units.
const pivot = { x: 560, y: 548 }
const gear = { x: 738, y: 655 }
const CRANK = 46
const TAIL = 178 // pivot to the pitman pin on the beam
const HEAD = 212 // pivot to the front of the horsehead
const WELL_TOP = 676
/** Where the tanker stops on the road, as a share of the road's length: beside the tank battery. */
const STOP = 0.69

let ctx: gsap.Context | undefined
let timelines: gsap.core.Animation[] = []
let angle = 0
let speed = props.pace

const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches

function rotate(dx: number, dy: number, rad: number) {
  return { x: pivot.x + dx * Math.cos(rad) - dy * Math.sin(rad), y: pivot.y + dx * Math.sin(rad) + dy * Math.cos(rad) }
}

/** One frame of the pumpjack: crank turns, beam rocks, pitman and polished rod follow. */
function drawPumpjack() {
  const pin = { x: gear.x + CRANK * Math.cos(angle), y: gear.y + CRANK * Math.sin(angle) }
  const tilt = 0.2 * Math.sin(angle) // radians; the tail drops when the crank pin drops
  const tail = rotate(TAIL, 10, tilt)
  const head = rotate(-HEAD, 34, tilt)
  const carrierY = head.y + 48

  beam.value?.setAttribute('transform', `rotate(${(tilt * 180) / Math.PI} ${pivot.x} ${pivot.y})`)
  crank.value?.setAttribute('transform', `rotate(${(angle * 180) / Math.PI} ${gear.x} ${gear.y})`)
  pitman.value?.setAttribute('x1', `${pin.x}`)
  pitman.value?.setAttribute('y1', `${pin.y}`)
  pitman.value?.setAttribute('x2', `${tail.x}`)
  pitman.value?.setAttribute('y2', `${tail.y}`)
  bridle.value?.setAttribute('x1', `${head.x}`)
  bridle.value?.setAttribute('y1', `${head.y}`)
  bridle.value?.setAttribute('x2', `${head.x}`)
  bridle.value?.setAttribute('y2', `${carrierY}`)
  carrier.value?.setAttribute('x', `${head.x - 11}`)
  carrier.value?.setAttribute('y', `${carrierY}`)
  rod.value?.setAttribute('x1', `${head.x}`)
  rod.value?.setAttribute('y1', `${carrierY}`)
  rod.value?.setAttribute('x2', `${head.x}`)
  rod.value?.setAttribute('y2', `${WELL_TOP}`)
}

function tick(_time: number, deltaMs: number) {
  angle += (deltaMs / 1000) * 1.15 * speed // about 11 strokes a minute at rest
  drawPumpjack()
}

onMounted(() => {
  drawPumpjack()
  if (reduced || !root.value) return

  ctx = gsap.context(() => {
    gsap.ticker.add(tick)

    // The tanker drives in, stops at the tank battery to load, and drives on.
    const truck = gsap.timeline({ repeat: -1, repeatDelay: 1.5 })
    truck
      .set('#truck', { opacity: 1 })
      .to('#truck', { motionPath: { path: '#road', align: '#road', alignOrigin: [0.5, 0.92], autoRotate: true, start: 0, end: STOP }, duration: 7, ease: 'power2.out' })
      .to('#hose', { opacity: 1, duration: 0.4 })
      .to('#hose-flow', { strokeDashoffset: -40, duration: 2.4, ease: 'none' }, '<')
      .to('#hose', { opacity: 0, duration: 0.3 })
      .to('#truck', { motionPath: { path: '#road', align: '#road', alignOrigin: [0.5, 0.92], autoRotate: true, start: STOP, end: 1 }, duration: 4.5, ease: 'power2.in' })
    const wheels = gsap.to('.wheel-spokes', { rotation: 360, transformOrigin: '50% 50%', repeat: -1, duration: 0.6, ease: 'none' })

    // Dust kicked up behind the moving truck.
    const dust = gsap.timeline({ repeat: -1 })
    dust.to('.dust', { scale: 2.4, opacity: 0, x: -50, y: -18, duration: 1.4, stagger: 0.18, ease: 'power1.out', transformOrigin: '50% 50%' })

    // The flare never burns quite the same way twice.
    const flare = gsap.to('#flame', {
      scaleY: () => gsap.utils.random(0.82, 1.18),
      scaleX: () => gsap.utils.random(0.9, 1.1),
      transformOrigin: '50% 100%', duration: 0.18, repeat: -1, repeatRefresh: true, ease: 'sine.inOut',
    })
    const glow = gsap.to('#sun-glow', { opacity: 0.55, scale: 1.06, transformOrigin: '50% 50%', duration: 4, yoyo: true, repeat: -1, ease: 'sine.inOut' })
    const stars = gsap.to('.star', { opacity: 0.15, duration: () => gsap.utils.random(1.2, 3), stagger: { each: 0.2, repeat: -1, yoyo: true } })
    const grass = gsap.to('.tuft', { rotation: 4, transformOrigin: '50% 100%', duration: 2.2, yoyo: true, repeat: -1, ease: 'sine.inOut', stagger: 0.3 })

    // Galahs: across the sky, wings beating.
    const birds = gsap.timeline({ repeat: -1 })
    birds.fromTo('#galahs', { x: -260, y: 0 }, { x: 1900, y: -60, duration: 32, ease: 'none' })
    const flap = gsap.to('.wing', { scaleY: -0.4, transformOrigin: '50% 100%', duration: 0.22, yoyo: true, repeat: -1, ease: 'sine.inOut', stagger: 0.07 })

    // The kangaroo hops left with her joey behind, stops halfway to look at the pumpjack, then carries on.
    // The joey is drawn at 58% scale, so it covers the same ground with longer steps in its own units.
    const hop = (target: string, height: number, length: number, beat: number) => {
      const tl = gsap.timeline()
      tl.to(target, { x: `-=${length}`, duration: beat, ease: 'none' })
        .to(target, { keyframes: { y: [0, -height, 0], easeEach: 'sine.inOut' }, duration: beat, ease: 'none' }, '<')
        .to(`${target} .lean`, { keyframes: { rotation: [0, -16, 10, 0] }, transformOrigin: '37% 100%', duration: beat, ease: 'none' }, '<')
      return tl
    }
    const mob = gsap.timeline({ repeat: -1, repeatDelay: 2.5 })
    mob.set(['#roo', '#joey'], { x: 0, y: 0 })
    for (let i = 0; i < 6; i++) mob.add(hop('#roo', 62, 150, 0.46)).add(hop('#joey', 70, 259, 0.46), '<0.08')
    mob.to('#roo .head', { rotation: -24, transformOrigin: '90% 90%', duration: 0.35, ease: 'power2.out' })
      .to('#roo .ear', { rotation: 18, transformOrigin: '50% 100%', duration: 0.12, yoyo: true, repeat: 3 })
      .to('#roo .head', { rotation: 0, transformOrigin: '90% 90%', duration: 0.4, delay: 0.8 })
    for (let i = 0; i < 7; i++) mob.add(hop('#roo', 62, 150, 0.46)).add(hop('#joey', 70, 259, 0.46), '<0.08')

    timelines = [truck, wheels, dust, flare, glow, stars, grass, birds, flap, mob]
    timelines.forEach((t) => t.timeScale(speed))
  }, root.value)
})

watch(
  () => props.pace,
  (pace) => {
    // Ease into the new speed rather than jump.
    gsap.to({ v: speed }, {
      v: pace, duration: 0.8, ease: 'power2.out',
      onUpdate() {
        speed = this.targets()[0].v
        timelines.forEach((t) => t.timeScale(speed))
      },
    })
  },
)

onBeforeUnmount(() => {
  gsap.ticker.remove(tick)
  ctx?.revert()
})
</script>

<template>
  <svg ref="root" class="scene" viewBox="0 -420 1600 1420" preserveAspectRatio="xMidYMax slice" role="img"
       aria-label="An outback oil lease at sunset: a pumpjack nods, a tanker loads at the tank battery and a kangaroo hops past.">
    <defs>
      <linearGradient id="sky" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0" stop-color="#0d1630" />
        <stop offset="0.45" stop-color="#2c2550" />
        <stop offset="0.7" stop-color="#8e4245" />
        <stop offset="0.88" stop-color="#ee8a45" />
        <stop offset="1" stop-color="#f7c06b" />
      </linearGradient>
      <radialGradient id="sun" cx="0.5" cy="0.5" r="0.5">
        <stop offset="0" stop-color="#fff1c4" />
        <stop offset="0.6" stop-color="#ffc46b" />
        <stop offset="1" stop-color="#f58a3a" />
      </radialGradient>
      <radialGradient id="glow" cx="0.5" cy="0.5" r="0.5">
        <stop offset="0" stop-color="#ffd58a" stop-opacity="0.75" />
        <stop offset="1" stop-color="#ffd58a" stop-opacity="0" />
      </radialGradient>
      <linearGradient id="earth" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0" stop-color="#b9643a" />
        <stop offset="0.45" stop-color="#9c4626" />
        <stop offset="1" stop-color="#5e2312" />
      </linearGradient>
      <linearGradient id="tank" x1="0" y1="0" x2="1" y2="0">
        <stop offset="0" stop-color="#c9c4bb" />
        <stop offset="0.45" stop-color="#f3efe8" />
        <stop offset="1" stop-color="#a9a399" />
      </linearGradient>
      <linearGradient id="tanker" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0" stop-color="#f4f6f7" />
        <stop offset="0.5" stop-color="#c7cfd4" />
        <stop offset="1" stop-color="#8d989f" />
      </linearGradient>
      <linearGradient id="flame-fill" x1="0" y1="1" x2="0" y2="0">
        <stop offset="0" stop-color="#ffde7a" />
        <stop offset="0.5" stop-color="#ff9a2e" />
        <stop offset="1" stop-color="#e2461b" stop-opacity="0.2" />
      </linearGradient>
    </defs>

    <!-- Sky -->
    <rect y="-420" width="1600" height="1100" fill="url(#sky)" />
    <g fill="#fff">
      <circle v-for="(s, i) in [[120,60],[260,140],[410,48],[530,120],[700,70],[860,150],[990,40],[1120,110],[1290,60],[1450,130],[1540,40],[340,220],[780,230],[1380,210],[200,-120],[460,-260],[640,-80],[900,-300],[1060,-150],[1240,-340],[1400,-60],[560,-380],[300,-330],[1500,-230],[760,-200],[1150,-20]]"
              :key="i" class="star" :cx="s[0]" :cy="s[1]" :r="i % 3 ? 1.4 : 2" opacity="0.8" />
    </g>
    <circle id="sun-glow" cx="1180" cy="610" r="230" fill="url(#glow)" opacity="0.35" />
    <circle cx="1180" cy="612" r="62" fill="url(#sun)" />

    <!-- Galahs -->
    <g id="galahs" fill="#e9a3b4">
      <g v-for="(b, i) in [[0,240],[46,262],[90,232]]" :key="i" :transform="`translate(${b[0]} ${b[1]})`">
        <ellipse cx="0" cy="0" rx="9" ry="4" fill="#d98a9e" />
        <circle cx="9" cy="-1" r="3.4" fill="#f1b9c6" />
        <path class="wing" d="M-4 -1 Q -2 -16 8 -14 Q 4 -6 4 -1 Z" fill="#b7b9bf" />
      </g>
    </g>

    <!-- Ranges: a far mesa line and nearer red hills -->
    <path d="M0 640 L0 572 C80 560 150 580 230 566 L290 530 L390 530 L430 560 C560 572 640 548 760 560 L820 538 L930 536 L968 566 C1080 580 1180 556 1290 570 L1350 546 L1440 546 L1480 574 C1530 580 1570 572 1600 576 L1600 640 Z"
          fill="#5b3453" opacity="0.9" />
    <path d="M0 650 L0 612 C140 596 260 622 420 606 C600 590 720 624 900 610 C1080 596 1240 628 1400 610 C1480 602 1550 612 1600 608 L1600 650 Z" fill="#7d3a2c" />

    <!-- Ground -->
    <rect y="636" width="1600" height="364" fill="url(#earth)" />
    <g fill="#00000018">
      <ellipse cx="300" cy="700" rx="160" ry="10" />
      <ellipse cx="1000" cy="690" rx="220" ry="9" />
      <ellipse cx="1450" cy="720" rx="140" ry="8" />
    </g>

    <!-- Gum trees -->
    <g fill="#2f1b14">
      <path d="M96 706 L102 610 C88 590 70 600 52 588 C30 574 44 548 70 552 C76 530 108 528 118 546 C140 532 170 546 160 570 C182 576 176 604 150 604 C134 612 118 606 110 612 L116 706 Z" />
      <path d="M1508 700 L1511 646 C1500 634 1484 640 1474 630 C1462 618 1476 602 1490 606 C1496 592 1516 592 1522 604 C1536 598 1552 608 1544 622 C1556 630 1548 646 1532 642 C1524 646 1518 646 1516 650 L1519 700 Z" />
    </g>

    <!-- Tank battery and flare -->
    <g>
      <rect x="1150" y="742" width="230" height="10" fill="#4a2a1d" opacity="0.6" />
      <g v-for="x in [1160, 1238]" :key="x">
        <rect :x="x" y="650" width="70" height="94" rx="5" fill="url(#tank)" stroke="#6e655a" stroke-width="1.5" />
        <ellipse :cx="x + 35" cy="650" rx="35" ry="7" fill="#e9e4dc" stroke="#6e655a" stroke-width="1.5" />
        <rect :x="x" y="700" width="70" height="7" fill="#f26b1d" />
        <path :d="`M${x + 62} 744 L${x + 62} 650 M${x + 68} 744 L${x + 68} 650`" stroke="#6e655a" stroke-width="1.5" />
      </g>
      <text x="1195" y="690" font-size="13" font-family="Barlow Condensed" font-weight="700" fill="#5d554b" text-anchor="middle">TK-01</text>
      <text x="1273" y="690" font-size="13" font-family="Barlow Condensed" font-weight="700" fill="#5d554b" text-anchor="middle">TK-02</text>
      <path d="M1312 730 L1340 730 L1340 760" fill="none" stroke="#4b555b" stroke-width="5" stroke-linecap="round" />
      <g id="hose" opacity="0">
        <path d="M1340 760 C1340 784 1300 790 1262 782" fill="none" stroke="#1d1d1d" stroke-width="5" />
        <path id="hose-flow" d="M1340 760 C1340 784 1300 790 1262 782" fill="none" stroke="#f7c06b" stroke-width="2" stroke-dasharray="6 14" />
      </g>
      <!-- Flare stack with guy wires -->
      <path d="M1395 745 L1395 548" stroke="#3a4248" stroke-width="7" />
      <path d="M1395 600 L1355 745 M1395 600 L1437 745" stroke="#3a4248" stroke-width="1.2" opacity="0.7" />
      <rect x="1389" y="544" width="12" height="8" fill="#22292d" />
      <path id="flame" d="M1395 545 C1379 528 1385 506 1395 482 C1405 506 1413 528 1395 545 Z" fill="url(#flame-fill)" />
      <circle cx="1395" cy="520" r="34" fill="url(#glow)" opacity="0.6" />
    </g>

    <!-- Dirt road -->
    <path d="M-80 830 C260 790 640 812 940 786 C1150 768 1260 780 1330 790 C1440 805 1560 790 1700 772" fill="none" stroke="#5e2a17" stroke-width="44" opacity="0.35" />
    <path id="road" d="M-80 830 C260 790 640 812 940 786 C1150 768 1260 780 1330 790 C1440 805 1560 790 1700 772" fill="none" stroke="#d2875a" stroke-width="34" />
    <path d="M-80 826 C260 786 640 808 940 782 C1150 764 1260 776 1330 786 C1440 801 1560 786 1700 768" fill="none" stroke="#b86e44" stroke-width="2" stroke-dasharray="30 18" opacity="0.7" />

    <!-- Pumpjack -->
    <g>
      <rect x="330" y="716" width="480" height="14" rx="2" fill="#1d2930" />
      <rect x="330" y="728" width="480" height="5" fill="#00000030" />
      <!-- Wellhead -->
      <rect x="333" y="676" width="24" height="12" rx="2" fill="#3c4a52" />
      <rect x="328" y="688" width="34" height="10" rx="2" fill="#2a363d" />
      <rect x="337" y="698" width="16" height="18" fill="#3c4a52" />
      <path d="M353 704 L392 704" stroke="#2a363d" stroke-width="6" />
      <circle cx="396" cy="704" r="7" fill="#f26b1d" />
      <!-- Samson post -->
      <path d="M512 716 L556 552 L606 716" fill="none" stroke="#2f444f" stroke-width="11" stroke-linejoin="round" />
      <path d="M530 650 L588 650" stroke="#2f444f" stroke-width="6" />
      <!-- Gearbox and prime mover -->
      <rect x="702" y="628" width="74" height="72" rx="10" fill="#26353e" />
      <rect x="708" y="700" width="62" height="16" fill="#1d2930" />
      <rect x="784" y="672" width="40" height="30" rx="5" fill="#33454f" />
      <path d="M776 684 L784 684" stroke="#111" stroke-width="3" />
      <!-- Crank arms and counterweights -->
      <g ref="crank">
        <rect :x="gear.x - 6" :y="gear.y - 8" width="62" height="16" rx="6" fill="#33454f" />
        <path :d="`M${gear.x - 4} ${gear.y - 30} L${gear.x - 56} ${gear.y - 22} A 40 40 0 0 0 ${gear.x - 56} ${gear.y + 22} L${gear.x - 4} ${gear.y + 30} Z`" fill="#f26b1d" />
        <circle :cx="gear.x" :cy="gear.y" r="10" fill="#1d2930" />
      </g>
      <line ref="pitman" stroke="#2f444f" stroke-width="7" stroke-linecap="round" />
      <!-- Walking beam with horsehead; rotated as one piece about the saddle bearing -->
      <g ref="beam">
        <rect :x="pivot.x - 200" :y="pivot.y - 10" width="384" height="22" rx="3" fill="#24343d" />
        <rect :x="pivot.x - 200" :y="pivot.y - 10" width="384" height="5" fill="#ffffff22" />
        <path :d="`M${pivot.x - 196} ${pivot.y - 22} C${pivot.x - 232} ${pivot.y - 12} ${pivot.x - 236} ${pivot.y + 26} ${pivot.x - 212} ${pivot.y + 44} L${pivot.x - 184} ${pivot.y + 36} L${pivot.x - 184} ${pivot.y - 18} Z`"
              fill="#f26b1d" />
        <rect :x="pivot.x + 166" :y="pivot.y - 6" width="26" height="30" rx="4" fill="#33454f" />
        <circle :cx="pivot.x" :cy="pivot.y" r="9" fill="#1d2930" stroke="#55707e" stroke-width="2" />
      </g>
      <line ref="bridle" stroke="#121212" stroke-width="2.5" />
      <rect ref="carrier" width="22" height="6" rx="1" fill="#1d2930" />
      <line ref="rod" stroke="#c9d1d5" stroke-width="3.5" />
      <text x="580" y="760" font-size="15" font-family="Barlow Condensed" font-weight="700" fill="#f7c06b" opacity="0.8" text-anchor="middle">GDG-02</text>
    </g>

    <!-- Tanker, driving the road (MotionPath moves this group) -->
    <g id="truck" opacity="0">
      <g transform="scale(0.62)">
        <g fill="#c9b19b" opacity="0.7">
          <circle class="dust" cx="-150" cy="-14" r="10" />
          <circle class="dust" cx="-158" cy="-8" r="8" />
          <circle class="dust" cx="-146" cy="-20" r="7" />
          <circle class="dust" cx="-162" cy="-16" r="9" />
        </g>
        <rect x="-140" y="-78" width="196" height="56" rx="26" fill="url(#tanker)" stroke="#6d777d" stroke-width="2" />
        <rect x="-140" y="-56" width="196" height="7" fill="#f26b1d" />
        <rect x="-120" y="-86" width="22" height="10" rx="2" fill="#8d989f" />
        <rect x="-40" y="-86" width="22" height="10" rx="2" fill="#8d989f" />
        <rect x="-146" y="-24" width="210" height="9" fill="#2a2f33" />
        <path d="M62 -16 L62 -78 L104 -78 L124 -48 L132 -46 L132 -16 Z" fill="#f26b1d" stroke="#a9440f" stroke-width="2" />
        <path d="M70 -72 L100 -72 L114 -50 L70 -50 Z" fill="#203540" />
        <rect x="126" y="-30" width="10" height="8" fill="#ffd58a" />
        <rect x="56" y="-96" width="6" height="34" fill="#3a3f43" />
        <g v-for="x in [-118, -86, 0, 104]" :key="x" :transform="`translate(${x} -12)`">
          <circle r="15" fill="#1b1d1f" />
          <circle r="7" fill="#6d777d" />
          <g class="wheel-spokes"><path d="M-6 0 L6 0 M0 -6 L0 6" stroke="#2a2f33" stroke-width="2" /></g>
        </g>
      </g>
    </g>

    <!-- Kangaroo and joey: drawn facing left, feet at the origin -->
    <g transform="translate(1720 912)">
      <g id="roo">
        <ellipse cx="-6" cy="4" rx="56" ry="7" fill="#00000030" />
        <g class="lean" fill="#6b3418">
          <path d="M14 -40 C46 -32 86 -12 122 0 L118 6 C80 -2 40 -14 6 -24 Z" />
          <path d="M-36 -98 C-46 -82 -46 -56 -32 -34 C-20 -14 4 -10 18 -26 C30 -42 24 -70 6 -90 C-8 -104 -26 -108 -36 -98 Z" />
          <path d="M-8 -48 C10 -54 26 -40 22 -18 C18 -4 4 0 -6 -2 L-48 0 L-50 -6 L-14 -10 C-18 -22 -20 -40 -8 -48 Z" />
          <path d="M-38 -70 L-52 -58 L-50 -54 L-36 -62" stroke="#6b3418" stroke-width="5" stroke-linecap="round" />
          <path d="M-30 -74 C-30 -84 -40 -88 -44 -82" fill="none" stroke="#8a4a26" stroke-width="3" />
          <g class="head">
            <path d="M-26 -104 C-28 -118 -42 -126 -54 -120 C-62 -116 -70 -112 -72 -106 C-70 -100 -58 -100 -50 -100 C-42 -96 -30 -96 -26 -104 Z" />
            <path class="ear" d="M-34 -118 L-28 -146 L-24 -120 Z" />
            <path class="ear" d="M-42 -120 L-40 -146 L-33 -122 Z" />
            <circle cx="-50" cy="-112" r="2.2" fill="#140a06" />
            <circle cx="-71" cy="-106" r="2" fill="#140a06" />
          </g>
          <path d="M-30 -60 C-20 -58 -16 -46 -18 -36" fill="none" stroke="#a4673f" stroke-width="7" stroke-linecap="round" opacity="0.6" />
        </g>
      </g>
      <g transform="translate(150 0) scale(0.58)">
        <g id="joey">
          <ellipse cx="-6" cy="4" rx="56" ry="7" fill="#00000030" />
          <g class="lean" fill="#82451f">
            <path d="M14 -40 C46 -32 86 -12 122 0 L118 6 C80 -2 40 -14 6 -24 Z" />
            <path d="M-36 -98 C-46 -82 -46 -56 -32 -34 C-20 -14 4 -10 18 -26 C30 -42 24 -70 6 -90 C-8 -104 -26 -108 -36 -98 Z" />
            <path d="M-8 -48 C10 -54 26 -40 22 -18 C18 -4 4 0 -6 -2 L-48 0 L-50 -6 L-14 -10 C-18 -22 -20 -40 -8 -48 Z" />
            <path d="M-26 -104 C-28 -118 -42 -126 -54 -120 C-62 -116 -70 -112 -72 -106 C-70 -100 -58 -100 -50 -100 C-42 -96 -30 -96 -26 -104 Z" />
            <path d="M-34 -118 L-28 -150 L-24 -120 Z" />
            <path d="M-42 -120 L-40 -150 L-33 -122 Z" />
            <circle cx="-50" cy="-112" r="2.6" fill="#140a06" />
          </g>
        </g>
      </g>
    </g>

    <!-- Spinifex in the foreground -->
    <g fill="#a8893f">
      <path v-for="(t, i) in [[60,960],[250,985],[470,950],[690,990],[930,960],[1180,992],[1390,955],[1560,985]]" :key="i"
            class="tuft" :transform="`translate(${t[0]} ${t[1]})`"
            d="M-30 0 L-24 -26 L-18 0 L-12 -38 L-6 0 L0 -30 L6 0 L12 -42 L18 0 L24 -24 L30 0 Z" opacity="0.85" />
    </g>
    <rect y="940" width="1600" height="60" fill="#3d160a" opacity="0.35" />
  </svg>
</template>

<style scoped>
.scene {
  position: absolute;
  inset: 0;
  width: 100%;
  height: 100%;
  display: block;
}
</style>
