#!/usr/bin/env node
/*
 * Keçe karakter rig aracı (Karakterler)
 * --------------------------------------
 * Assets/MiniGames/Karakterler/*.png dosyalarındaki keçe karakterleri parçalarına ayırır,
 * uzuvlar arasındaki boşlukları kapatacak şekilde eklem (kemik) noktalarını hesaplar ve
 * Unity tarafı için şunları üretir:
 *   Parcalar/<karakter>/<Parca>.png (+ .meta: Sprite, pivot = eklem noktası)
 *   Parcalar/<karakter>/<karakter>_rig.json  (kemik hiyerarşisi; FeltCharacterRigBuilder okur)
 *
 * Kullanım (proje kökünden):
 *   node "Assets/MiniGames/Karakterler/Kaynak~/felt_rig_tool.js" [--preview <klasor>] [karakter ...]
 *
 * Sonra Unity'de: Karakterler > Rig Prefab'larını Yeniden Oluştur
 */
'use strict';
const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const { decode, encode } = require('./png.js');

// ---------------------------------------------------------------------------
// Karakter tanımları (koordinatlar kaynak PNG piksel koordinatlarıdır, y aşağı)
// R/L = karakterin KENDİ sağı/solu (kameraya baktığı için R ekranın solundadır).
// order: büyük sayı önde çizilir.
// ---------------------------------------------------------------------------
const HUMAN_ORDER = {
  Shin: 2, Thigh: 3, Leg: 3, Foot: 4, Forearm: 5, UpperArm: 6, Hand: 6, Body: 10, ForearmFront: 14, UpperArmFront: 15, Head: 20,
};

function standardBody(o) {
  // o: { head, body, upperArm:[R,L], forearm:[R,L], legs: { names:[...], R:[...pts], L:[...pts] }, footInFront }
  const parts = {
    Body: { at: o.body, order: HUMAN_ORDER.Body },
    Head: { at: o.head, parent: 'Body', joint: { type: 'head', overlap: o.headOverlap || 26 }, order: HUMAN_ORDER.Head },
  };
  const chains = { armR: [], armL: [], legR: [], legL: [] };
  ['R', 'L'].forEach((side, i) => {
    if (o.upperArm) {
      parts['UpperArm_' + side] = { at: o.upperArm[i], parent: 'Body', joint: { type: 'socket', into: 'Body', margin: o.shoulderMargin ?? 0.55 }, order: o.armsInFront ? HUMAN_ORDER.UpperArmFront : HUMAN_ORDER.UpperArm };
      chains['arm' + side].push('UpperArm_' + side);
    }
    if (o.forearm) {
      parts['Forearm_' + side] = { at: o.forearm[i], parent: 'UpperArm_' + side, joint: { type: 'limb', k: o.elbowK ?? 0.85 }, order: o.armsInFront ? HUMAN_ORDER.ForearmFront : HUMAN_ORDER.Forearm };
      chains['arm' + side].push('Forearm_' + side);
    }
    if (o.legs) {
      const names = o.legs.names;
      const pts = o.legs[side];
      names.forEach((nm, j) => {
        const full = nm + '_' + side;
        let joint;
        if (j === 0) joint = { type: 'socket', into: 'Body', margin: o.hipMargin ?? 0.55 };
        else if (nm === 'Foot') joint = { type: 'boot', inset: o.bootInset ?? 0.55, k: o.ankleK ?? 0.8 };
        else joint = { type: 'limb', k: o.kneeK ?? 0.85 };
        parts[full] = { at: pts[j], parent: j === 0 ? 'Hips' : names[j - 1] + '_' + side, joint, order: HUMAN_ORDER[nm] };
        if (nm === 'Foot' && o.footBehind) parts[full].order = 1;
        chains['leg' + side].push(full);
      });
    }
  });
  return { parts, chains };
}

/** Dört ayaklı (at/tay) yan görünüş: Body + ön bacak (Leg_F) + arka bacak (Leg_B). */
function quadruped(src, display, ppu) {
  return {
    src, ppu, display, kind: 'quadruped',
    parts: {
      Body: { at: [888, 392], order: 10 },
      Leg_F: { at: [751, 793], parent: 'Hips', joint: { type: 'socket', into: 'Body', margin: 0.55 }, order: 3 },
      Leg_B: { at: [1044, 786], parent: 'Hips', joint: { type: 'socket', into: 'Body', margin: 0.55 }, order: 4 },
    },
    // legR = ön bacak, legL = arka bacak (FeltQuadrupedAnimator böyle okur)
    chains: { armR: [], armL: [], legR: ['Leg_F'], legL: ['Leg_B'] },
  };
}

/** Bacakları gövdeyle tek parça hayvan (keçi, koyun, kuş): yalnızca Body kemiği. */
function singlePiece(src, display, at, ppu) {
  return {
    src, ppu, display, kind: 'quadruped',
    parts: { Body: { at, order: 10 } },
    chains: { armR: [], armL: [], legR: [], legL: [] },
  };
}

const CHARACTERS = {
  base: Object.assign({ src: 'base.png', ppu: 520, display: 'Temel Kalıp' }, standardBody({
    head: [938, 205], body: [956, 517], armsInFront: true, shoulderMargin: 0.4,
    upperArm: [[805, 493], [1109, 484]], forearm: [[752, 623], [1178, 607]],
    legs: { names: ['Thigh', 'Shin'], R: [[895, 767], [907, 932]], L: [[1030, 767], [1042, 932]] },
    headOverlap: 30,
  })),
  abi1: Object.assign({ src: 'abi1.png', ppu: 540, display: 'Abi 1' }, standardBody({
    head: [907, 164], body: [924, 505], armsInFront: true, shoulderMargin: 0.4,
    upperArm: [[764, 454], [1085, 443]], forearm: [[746, 604], [1107, 597]],
    legs: { names: ['Leg', 'Foot'], R: [[887, 781], [859, 956]], L: [[995, 780], [1026, 955]] },
    headOverlap: 26,
  })),
  'abi1-zirh': Object.assign({ src: 'abi1-zirh.png', ppu: 540, display: 'Abi 1 (Zırhlı)' }, standardBody({
    head: [907, 127], body: [920, 440],
    upperArm: [[755, 525], [1097, 498]], forearm: [[726, 652], [1136, 631]],
    legs: { names: ['Thigh', 'Shin', 'Foot'], R: [[860, 661], [870, 818], [851, 971]], L: [[998, 661], [1018, 818], [1043, 970]] },
    headOverlap: 30, hipMargin: 0.45,
  })),
  abi2: Object.assign({ src: 'abi2.png', ppu: 540, display: 'Abi 2' }, standardBody({
    head: [908, 165], body: [924, 505], armsInFront: true, shoulderMargin: 0.4,
    upperArm: [[764, 454], [1085, 443]], forearm: [[746, 604], [1107, 597]],
    legs: { names: ['Leg', 'Foot'], R: [[887, 781], [859, 956]], L: [[995, 780], [1026, 955]] },
    headOverlap: 26,
  })),
  'abi2-zirh': Object.assign({ src: 'abi2-zirh.png', ppu: 540, display: 'Abi 2 (Zırhlı)' }, standardBody({
    head: [917, 143], body: [920, 440],
    upperArm: [[755, 525], [1097, 498]], forearm: [[726, 652], [1136, 631]],
    legs: { names: ['Thigh', 'Shin', 'Foot'], R: [[860, 661], [870, 818], [851, 971]], L: [[998, 661], [1018, 818], [1043, 970]] },
    headOverlap: 30, hipMargin: 0.45,
  })),
  baba: (() => {
    const c = Object.assign({ src: 'baba.png', ppu: 500, display: 'Baba' }, standardBody({
      head: [952, 202], body: [966, 607],
      legs: { names: ['Leg', 'Foot'], R: [[905, 800], [858, 958]], L: [[1030, 800], [1059, 958]] },
      headOverlap: 18, footBehind: true, bootInset: 0.9,
    }));
    // Pantolon gövdeyle tek parça: bacakları kalçadan kes (bkz. cutLegs)
    c.cutLegs = { pivotY: 690, crotchSearch: [700, 880], bodyOverlap: 22 };
    c.parts.Leg_R.cut = true; c.parts.Leg_L.cut = true;
    // Kollar yok, sadece eller: elin üstü omzun altına girer
    c.parts.Hand_R = { at: [773, 587], parent: 'Body', joint: { type: 'socket', into: 'Body', margin: 0.5 }, order: HUMAN_ORDER.Hand - 1 };
    c.parts.Hand_L = { at: [1144, 582], parent: 'Body', joint: { type: 'socket', into: 'Body', margin: 0.5 }, order: HUMAN_ORDER.Hand - 1 };
    c.chains.armR = ['Hand_R']; c.chains.armL = ['Hand_L'];
    return c;
  })(),
  // Büyük: baba ile aynı gövde/pantolon/el/ayak kalıbı, farklı (topuzlu, bantlı) kafa
  buyuk: (() => {
    const c = Object.assign({ src: 'buyuk.png', ppu: 500, display: 'Büyük' }, standardBody({
      head: [960, 177], body: [966, 607],
      legs: { names: ['Leg', 'Foot'], R: [[905, 800], [858, 958]], L: [[1030, 800], [1059, 958]] },
      headOverlap: 18, footBehind: true, bootInset: 0.9,
    }));
    c.cutLegs = { pivotY: 690, crotchSearch: [700, 880], bodyOverlap: 22 };
    c.parts.Leg_R.cut = true; c.parts.Leg_L.cut = true;
    c.parts.Hand_R = { at: [773, 587], parent: 'Body', joint: { type: 'socket', into: 'Body', margin: 0.5 }, order: HUMAN_ORDER.Hand - 1 };
    c.parts.Hand_L = { at: [1144, 582], parent: 'Body', joint: { type: 'socket', into: 'Body', margin: 0.5 }, order: HUMAN_ORDER.Hand - 1 };
    c.chains.armR = ['Hand_R']; c.chains.armL = ['Hand_L'];
    return c;
  })(),
  // Çocuk: abi1 ile aynı kalıp, saçsız kafa
  cocuk: Object.assign({ src: 'cocuk.png', ppu: 660, display: 'Çocuk' }, standardBody({
    head: [907, 179], body: [924, 505], armsInFront: true, shoulderMargin: 0.4,
    upperArm: [[764, 454], [1085, 443]], forearm: [[746, 604], [1107, 597]],
    legs: { names: ['Leg', 'Foot'], R: [[887, 781], [859, 956]], L: [[995, 780], [1026, 955]] },
    headOverlap: 26,
  })),
  // Genç: abi*-zirh ile aynı kalıp (uyluk + baldır + ayak), çıplak kafa
  genc: Object.assign({ src: 'genc.png', ppu: 540, display: 'Genç' }, standardBody({
    head: [916, 158], body: [920, 440],
    upperArm: [[755, 525], [1097, 498]], forearm: [[726, 652], [1136, 631]],
    legs: { names: ['Thigh', 'Shin', 'Foot'], R: [[860, 661], [870, 818], [851, 971]], L: [[998, 661], [1018, 818], [1043, 970]] },
    headOverlap: 30, hipMargin: 0.45,
  })),
  // Ofis: takım elbise; pantolon ayrı tek parça (ayak yok) → cutPants ile iki bacağa bölünür
  ofis: (() => {
    const c = Object.assign({ src: 'ofis.png', ppu: 520, display: 'Ofis Çalışanı' }, standardBody({
      head: [875, 212], body: [878, 595],
      upperArm: [[711, 540], [1053, 520]], forearm: [[657, 671], [1098, 639]],
      legs: { names: ['Leg'], R: [[840, 900]], L: [[960, 900]] },
      headOverlap: 26,
    }));
    c.cutPants = { at: [888, 881], pivotY: 832, crotchSearch: [780, 990], lift: 85 };
    c.parts.Leg_R.cut = true; c.parts.Leg_L.cut = true;
    return c;
  })(),
  anne: {
    src: 'anne.png', ppu: 552, display: 'Anne',
    // Kolluklar (beyaz kabarık kol) elbiseyle tek parça: renk ile kesilir, altı doldurulur
    cutSleeves: {
      UpperArm_R: { seed: [820, 580], box: [740, 470, 900, 680] },
      UpperArm_L: { seed: [1090, 570], box: [1010, 470, 1160, 680] },
    },
    parts: {
      Body: { at: [948, 618], order: 10 },
      UpperArm_R: { cut: true, parent: 'Body', joint: { type: 'fixed', pivot: [858, 540] }, order: 15 },
      UpperArm_L: { cut: true, parent: 'Body', joint: { type: 'fixed', pivot: [1050, 535] }, order: 15 },
      Forearm_R: { at: [756, 721], parent: 'UpperArm_R', joint: { type: 'socket', into: 'UpperArm_R', margin: 0.6 }, order: 14 },
      Forearm_L: { at: [1134, 726], parent: 'UpperArm_L', joint: { type: 'socket', into: 'UpperArm_L', margin: 0.6 }, order: 14 },
    },
    chains: { armR: ['UpperArm_R', 'Forearm_R'], armL: ['UpperArm_L', 'Forearm_L'], legR: [], legL: [] },
    noHead: true,
  },
  // Cariye (kadınlar için genel): anne ile aynı kalıp, taçsız → aynı kolluk kesimi ve ön kollar
  cariye: {
    src: 'cariye.png', ppu: 552, display: 'Cariye (kadın)',
    cutSleeves: {
      UpperArm_R: { seed: [820, 580], box: [740, 470, 900, 680], minLum: 140, maxChroma: 18 },
      UpperArm_L: { seed: [1090, 570], box: [1010, 470, 1160, 680], minLum: 140, maxChroma: 18 },
    },
    parts: {
      Body: { at: [948, 618], order: 10 },
      UpperArm_R: { cut: true, parent: 'Body', joint: { type: 'fixed', pivot: [858, 540] }, order: 15 },
      UpperArm_L: { cut: true, parent: 'Body', joint: { type: 'fixed', pivot: [1050, 535] }, order: 15 },
      Forearm_R: { at: [756, 721], parent: 'UpperArm_R', joint: { type: 'socket', into: 'UpperArm_R', margin: 0.6 }, order: 14 },
      Forearm_L: { at: [1134, 726], parent: 'UpperArm_L', joint: { type: 'socket', into: 'UpperArm_L', margin: 0.6 }, order: 14 },
    },
    chains: { armR: ['UpperArm_R', 'Forearm_R'], armL: ['UpperArm_L', 'Forearm_L'], legR: [], legL: [] },
    noHead: true,
  },
  // Ayakta Lala: baş, gövde, üst/ön kollar ayrı; pantolon tek parça (ofis gibi) → iki bacağa bölünür, gövdenin altına kayar
  'lala-ayakta': (() => {
    const c = Object.assign({ src: 'lala-ayakta.png', ppu: 560, display: 'Lala (ayakta)' }, standardBody({
      head: [955, 163], body: [947, 561],
      upperArm: [[733, 505], [1166, 495]], forearm: [[708, 711], [1208, 699]],
      legs: { names: ['Leg'], R: [[900, 900]], L: [[1040, 900]] },
      headOverlap: 26,
    }));
    c.cutPants = { at: [970, 884], pivotY: 818, crotchSearch: [760, 1020], lift: 88 };
    c.parts.Leg_R.cut = true; c.parts.Leg_L.cut = true;
    return c;
  })(),
  // Eğerli Kır (ordugâh, beyin atı): at3 kalıbı + eyer
  'kir-egerli': quadruped('kir-egerli.png', 'Kır (eğerli)', 400),
  // Köpek: gövde (baş dahil) + ayrı kuyruk + ön/arka bacak
  kopek: {
    src: 'kopek.png', ppu: 900, display: 'Köpek', kind: 'quadruped',
    parts: {
      Body: { at: [905, 478], order: 10 },
      Tail: { at: [1292, 379], parent: 'Body', joint: { type: 'socket', into: 'Body', margin: 0.5, end: 'dist' }, order: 9 },
      Leg_F: { at: [877, 733], parent: 'Hips', joint: { type: 'socket', into: 'Body', margin: 0.55 }, order: 3 },
      Leg_B: { at: [1031, 729], parent: 'Hips', joint: { type: 'socket', into: 'Body', margin: 0.55 }, order: 4 },
    },
    chains: { armR: [], armL: [], legR: ['Leg_F'], legL: ['Leg_B'] },
  },
  // Bacakları gövdeyle tek parça çizilmiş küçük hayvanlar: tek kemik (Body), yürürken sallanır, yemde eğilir
  keci: singlePiece('keci.png', 'Keçi', [894, 529], 520),
  koyun: singlePiece('koyun.png', 'Koyun', [902, 544], 520),
  kus: singlePiece('kus.png', 'Kuş (kumru)', [908, 574], 700),
  // Atlar ve taylar: yandan görünüş, baş ekranın solunda. Gövde (baş + boyun + yele + kuyruk) tek parça,
  // ön ve arka bacak gövdenin ARKASINA girer. tayN.png = atN.png (aynı çizim; tay daha küçük ölçekli).
  at1: quadruped('at1.png', 'At 1 (açık kahve)', 400),
  at2: quadruped('at2.png', 'At 2 (kahve)', 400),
  at3: quadruped('at3.png', 'At 3 (beyaz-kır)', 400),
  at4: quadruped('at4.png', 'At 4 (koyu, yağız)', 400),
  tay1: quadruped('tay1.png', 'Tay 1 (açık kahve)', 620),
  tay2: quadruped('tay2.png', 'Tay 2 (kahve)', 620),
  tay3: quadruped('tay3.png', 'Tay 3 (beyaz)', 620),
  tay4: quadruped('tay4.png', 'Tay 4 (koyu)', 620),
  lala: {
    src: 'lala.png', ppu: 640, display: 'Lala (oturan)', seated: true,
    parts: {
      Body: { at: [944, 712], order: 10 },
      Head: { at: [953, 208], parent: 'Body', joint: { type: 'head', overlap: 24 }, order: 20 },
      UpperArm_R: { at: [673, 640], parent: 'Body', joint: { type: 'socket', into: 'Body', margin: 0.45 }, order: 6 },
      UpperArm_L: { at: [1220, 628], parent: 'Body', joint: { type: 'socket', into: 'Body', margin: 0.45 }, order: 6 },
      Forearm_R: { at: [642, 901], parent: 'UpperArm_R', joint: { type: 'limb', k: 1.0, minFrac: 0.45 }, order: 5 },
      Forearm_L: { at: [1273, 885], parent: 'UpperArm_L', joint: { type: 'limb', k: 1.0, minFrac: 0.45 }, order: 5 },
    },
    chains: { armR: ['UpperArm_R', 'Forearm_R'], armL: ['UpperArm_L', 'Forearm_L'], legR: [], legL: [] },
  },
};

// ---------------------------------------------------------------------------
// Yardımcılar
// ---------------------------------------------------------------------------
const V = {
  add: (a, b) => [a[0] + b[0], a[1] + b[1]],
  sub: (a, b) => [a[0] - b[0], a[1] - b[1]],
  mul: (a, s) => [a[0] * s, a[1] * s],
  len: (a) => Math.hypot(a[0], a[1]),
  norm: (a) => { const l = Math.hypot(a[0], a[1]) || 1; return [a[0] / l, a[1] / l]; },
  dot: (a, b) => a[0] * b[0] + a[1] * b[1],
};

/** Bir parça: kaynak görüntü koordinatlarında RGBA katman (tam görüntü boyutunda seyrek tutulur). */
class Layer {
  constructor(w, h) { this.w = w; this.h = h; this.data = Buffer.alloc(w * h * 4); }
  alpha(x, y) { if (x < 0 || y < 0 || x >= this.w || y >= this.h) return 0; return this.data[(y * this.w + x) * 4 + 3]; }
  bbox() {
    let x0 = this.w, y0 = this.h, x1 = -1, y1 = -1;
    for (let y = 0; y < this.h; y++) for (let x = 0; x < this.w; x++) if (this.data[(y * this.w + x) * 4 + 3] > 0) {
      if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y;
    }
    return { x0, y0, x1, y1 };
  }
  solidPoints(th = 128) {
    const pts = [];
    for (let y = 0; y < this.h; y++) for (let x = 0; x < this.w; x++) if (this.data[(y * this.w + x) * 4 + 3] >= th) pts.push([x + 0.5, y + 0.5]);
    return pts;
  }
}

/** Alfa >= 128 bileşenlerini etiketle, yarı saydam kenar piksellerini en yakın bileşene ver. */
function labelComponents(img) {
  const { w, h, data } = img;
  const lab = new Int32Array(w * h).fill(-1);
  const stack = new Int32Array(w * h);
  let n = 0;
  for (let s = 0; s < w * h; s++) {
    if (lab[s] !== -1 || data[s * 4 + 3] < 128) continue;
    let sp = 0; stack[sp++] = s; lab[s] = n;
    while (sp) {
      const q = stack[--sp]; const x = q % w, y = (q / w) | 0;
      for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) {
        const nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
        const k = ny * w + nx; if (lab[k] === -1 && data[k * 4 + 3] >= 128) { lab[k] = n; stack[sp++] = k; }
      }
    }
    n++;
  }
  // kenar halkası: alfa>0 etiketsiz pikselleri 4 adıma kadar BFS ile yay
  let frontier = [];
  for (let k = 0; k < w * h; k++) if (lab[k] !== -1) frontier.push(k);
  for (let step = 0; step < 4; step++) {
    const next = [];
    for (const q of frontier) {
      const x = q % w, y = (q / w) | 0;
      for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) {
        const nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
        const k = ny * w + nx; if (lab[k] === -1 && data[k * 4 + 3] > 0) { lab[k] = lab[q]; next.push(k); }
      }
    }
    frontier = next;
  }
  return { lab, count: n };
}

function layerFromLabel(img, lab, id) {
  const L = new Layer(img.w, img.h);
  for (let k = 0; k < img.w * img.h; k++) if (lab[k] === id) img.data.copy(L.data, k * 4, k * 4, k * 4 + 4);
  return L;
}

function findComponentAt(img, lab, pt) {
  const [px, py] = pt.map(Math.round);
  const direct = lab[py * img.w + px];
  if (direct >= 0) return direct;
  // en yakın etiketli piksel
  let best = -1, bd = 1e9;
  for (let r = 1; r < 200 && best < 0; r++) {
    for (let dy = -r; dy <= r; dy++) for (let dx = -r; dx <= r; dx++) {
      if (Math.max(Math.abs(dx), Math.abs(dy)) !== r) continue;
      const x = px + dx, y = py + dy; if (x < 0 || y < 0 || x >= img.w || y >= img.h) continue;
      const l = lab[y * img.w + x]; const d = dx * dx + dy * dy;
      if (l >= 0 && d < bd) { bd = d; best = l; }
    }
  }
  return best;
}

/** PCA tabanlı uzuv geometrisi. u = ana eksen (aşağı doğru), n = dik eksen. */
function limbGeom(layer) {
  const pts = layer.solidPoints();
  let mx = 0, my = 0; for (const p of pts) { mx += p[0]; my += p[1]; } mx /= pts.length; my /= pts.length;
  let sxx = 0, syy = 0, sxy = 0;
  for (const p of pts) { const dx = p[0] - mx, dy = p[1] - my; sxx += dx * dx; syy += dy * dy; sxy += dx * dy; }
  const theta = 0.5 * Math.atan2(2 * sxy, sxx - syy);
  let u = [Math.cos(theta), Math.sin(theta)];
  if (u[1] < 0) u = [-u[0], -u[1]];
  const n = [-u[1], u[0]];
  let tMin = 1e9, tMax = -1e9;
  const ts = pts.map((p) => { const d = [p[0] - mx, p[1] - my]; const t = V.dot(d, u), v = V.dot(d, n); if (t < tMin) tMin = t; if (t > tMax) tMax = t; return [t, v]; });
  const L = Math.ceil(tMax - tMin) + 1;
  const vmin = new Float64Array(L).fill(1e9), vmax = new Float64Array(L).fill(-1e9);
  for (const [t, v] of ts) { const b = Math.floor(t - tMin); if (v < vmin[b]) vmin[b] = v; if (v > vmax[b]) vmax[b] = v; }
  let hwMax = 0; for (let b = 0; b < L; b++) if (vmax[b] > vmin[b]) hwMax = Math.max(hwMax, (vmax[b] - vmin[b]) / 2);
  return { mean: [mx, my], u, n, tMin, tMax, L, vmin, vmax, hwMax, len: tMax - tMin, pts };
}

function sliceAt(g, b) {
  // 3 dilimlik ortalama
  let lo = 0, hi = 0, c = 0;
  for (let k = b - 1; k <= b + 1; k++) if (k >= 0 && k < g.L && g.vmax[k] > g.vmin[k]) { lo += g.vmin[k]; hi += g.vmax[k]; c++; }
  if (!c) return { hw: 0, vc: 0 };
  lo /= c; hi /= c; return { hw: (hi - lo) / 2, vc: (hi + lo) / 2 };
}

/** Uzvun ucundaki "perçin" noktası: yuvarlak ucun eğrilik merkezi (uç yarıçapı kadar içeride). */
function endPin(g, which, k = 1, minFrac = 0.3) {
  const bin = (s) => (which === 'prox' ? s : g.L - 1 - s);
  let s = 1;
  while (s < g.L * 0.35 && sliceAt(g, bin(s)).hw < s) s++;
  let depth = Math.max(k * s, minFrac * g.hwMax);
  depth = Math.min(depth, g.len * 0.4);
  const tipSl = sliceAt(g, bin(2));
  const pinSl = sliceAt(g, bin(Math.round(depth)));
  const tT = which === 'prox' ? g.tMin : g.tMax;
  const tP = which === 'prox' ? g.tMin + depth : g.tMax - depth;
  const at = (t, v) => V.add(g.mean, V.add(V.mul(g.u, t), V.mul(g.n, v)));
  return { tip: at(tT, tipSl.vc), pin: at(tP, pinSl.vc), depth, hw: g.hwMax };
}

/** Katmandaki (ofsetli) en yakın opak noktayı bul. */
function nearestSolid(points, offset, q) {
  let best = null, bd = 1e18;
  for (const p of points) {
    const x = p[0] + offset[0], y = p[1] + offset[1];
    const d = (x - q[0]) ** 2 + (y - q[1]) ** 2;
    if (d < bd) { bd = d; best = [x, y]; }
  }
  return { p: best, d: Math.sqrt(bd) };
}

function isInside(layer, offset, q) {
  return layer.alpha(Math.floor(q[0] - offset[0]), Math.floor(q[1] - offset[1])) >= 128;
}

// ---------------------------------------------------------------------------
// Özel kesimler
// ---------------------------------------------------------------------------
/** Anne: beyaz kolluğu renk ile gövdeden ayır, altta kalan elbise/saç bölgesini doldur. */
function cutSleeves(img, body, spec) {
  const out = {};
  const W = img.w, H = img.h;
  const removedAll = new Uint8Array(W * H);
  for (const [name, s] of Object.entries(spec)) {
    const [bx0, by0, bx1, by1] = s.box;
    const isSleeve = (x, y) => {
      if (x < bx0 || y < by0 || x > bx1 || y > by1) return false;
      const i = (y * W + x) * 4; if (body.data[i + 3] < 100) return false;
      const r = body.data[i], g = body.data[i + 1], b = body.data[i + 2];
      const mx = Math.max(r, g, b), mn = Math.min(r, g, b);
      return mx - mn < (s.maxChroma ?? 30) && (r + g + b) / 3 > (s.minLum ?? 115);   // minLum: açık renk kolluk (cariye: gri yelekten ayırmak için)
    };
    const mask = new Uint8Array(W * H);
    const st = [[s.seed[0], s.seed[1]]]; mask[s.seed[1] * W + s.seed[0]] = 1;
    while (st.length) {
      const [x, y] = st.pop();
      for (const [dx, dy] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) {
        const nx = x + dx, ny = y + dy; const k = ny * W + nx;
        if (!mask[k] && isSleeve(nx, ny)) { mask[k] = 1; st.push([nx, ny]); }
      }
    }
    // delikleri kapat (doku içindeki koyu benekler) – satır bazlı iç dolgu
    for (let y = by0; y <= by1; y++) {
      let first = -1, last = -1;
      for (let x = bx0; x <= bx1; x++) if (mask[y * W + x]) { if (first < 0) first = x; last = x; }
      for (let x = first; x >= 0 && x <= last; x++) mask[y * W + x] = 1;
    }
    // gölge/kenar halkası için 3 px genişlet (yalnızca gövde pikselleri)
    for (let it = 0; it < 3; it++) {
      const add = [];
      for (let y = by0 - 4; y <= by1 + 4; y++) for (let x = bx0 - 4; x <= bx1 + 4; x++) {
        const k = y * W + x; if (mask[k] || body.data[k * 4 + 3] === 0) continue;
        const r = body.data[k * 4], g = body.data[k * 4 + 1], b = body.data[k * 4 + 2];
        if (body.data[k * 4 + 3] >= 200 && Math.max(r, g, b) - Math.min(r, g, b) > 34) continue;
        if (mask[k - 1] || mask[k + 1] || mask[k - W] || mask[k + W]) add.push(k);
      }
      for (const k of add) mask[k] = 1;
    }
    const L = new Layer(W, H);
    for (let k = 0; k < W * H; k++) if (mask[k]) { body.data.copy(L.data, k * 4, k * 4, k * 4 + 4); removedAll[k] = 1; }
    out[name] = { layer: L, mask };
  }
  // Gövde silüetini kolluğun altında tahmin et: kolluğun üstündeki ve altındaki satırlarda gövde kenarı
  for (const [name, { mask }] of Object.entries(out)) {
    const s = spec[name];
    let my0 = H, my1 = 0, mxSum = 0, c = 0;
    for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) if (mask[y * W + x]) { if (y < my0) my0 = y; if (y > my1) my1 = y; mxSum += x; c++; }
    const cx = mxSum / c;
    const leftSide = cx < W / 2 ? true : false; // ekranın solundaki kolluk
    const edgeAt = (y) => {
      // kolluk dışındaki gövde piksellerinin dış kenarı
      if (leftSide) { for (let x = 0; x < W; x++) if (body.data[(y * W + x) * 4 + 3] >= 128 && !removedAll[y * W + x]) return x; }
      else { for (let x = W - 1; x >= 0; x--) if (body.data[(y * W + x) * 4 + 3] >= 128 && !removedAll[y * W + x]) return x; }
      return null;
    };
    const yA = my0 - 2, yB = my1 + 2;
    const xA = edgeAt(yA), xB = edgeAt(yB);
    s._edge = { yA, xA, yB, xB, leftSide };
  }
  // Kolluğun elbiseye düşen gölge bandı (6 px): gövdeden silinip doldurulur, gölge kolluğa taşınır
  const SHADOW = 6;
  const band = new Int8Array(W * H).fill(-1); // hangi kolluğa ait
  const names = Object.keys(out);
  names.forEach((name, ni) => {
    const { mask } = out[name];
    let front = []; for (let k = 0; k < W * H; k++) if (mask[k]) front.push(k);
    const seen = new Uint8Array(W * H);
    for (let d = 0; d < SHADOW; d++) {
      const nx = [];
      for (const k of front) for (const nk of [k - 1, k + 1, k - W, k + W]) {
        if (seen[nk] || removedAll[nk] || body.data[nk * 4 + 3] < 200) continue;
        seen[nk] = 1; band[nk] = ni; nx.push(nk);
      }
      front = nx;
    }
  });
  const original = Buffer.from(body.data);
  // Gövdeden çıkar
  for (let k = 0; k < W * H; k++) if (removedAll[k]) body.data[k * 4 + 3] = 0;
  // Doldurulacak bölge: (kaldırılan pikseller ∩ tahmini gövde silüeti) ∪ gölge bandı
  const hole = new Uint8Array(W * H);
  for (const [name, { mask }] of Object.entries(out)) {
    const e = spec[name]._edge;
    for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
      const k = y * W + x; if (!mask[k]) continue;
      const t = Math.min(1, Math.max(0, (y - e.yA) / (e.yB - e.yA)));
      const xe = e.xA + (e.xB - e.xA) * t;
      if (e.leftSide ? x >= xe : x <= xe) hole[k] = 1;
    }
  }
  for (let k = 0; k < W * H; k++) if (band[k] >= 0) hole[k] = 1;
  inpaint(body, hole);
  // gölgeyi kolluk katmanına yarı saydam siyah olarak ekle (dinlenme pozunda orijinal görünüm korunur)
  const lum = (b, k) => 0.299 * b[k * 4] + 0.587 * b[k * 4 + 1] + 0.114 * b[k * 4 + 2];
  for (let k = 0; k < W * H; k++) {
    if (band[k] < 0) continue;
    const lo = lum(original, k), li = Math.max(1, lum(body.data, k));
    const a = Math.min(0.85, Math.max(0, 1 - lo / li));
    if (a < 0.04) continue;
    const L = out[names[band[k]]].layer;
    L.data[k * 4] = 0; L.data[k * 4 + 1] = 0; L.data[k * 4 + 2] = 0; L.data[k * 4 + 3] = Math.round(a * 255);
  }
  keepLargest(body);
  return out;
}

/** Katmanda yalnızca en büyük bağlı parçayı bırak (kesimden kalan kırıntıları temizler). */
function keepLargest(layer) {
  const W = layer.w, H = layer.h; const lab = new Int32Array(W * H).fill(-1); const sizes = [];
  const st = [];
  for (let s0 = 0; s0 < W * H; s0++) {
    if (lab[s0] !== -1 || layer.data[s0 * 4 + 3] === 0) continue;
    const id = sizes.length; let n = 0; st.push(s0); lab[s0] = id;
    while (st.length) {
      const q = st.pop(); n++; const x = q % W, y = (q / W) | 0;
      for (let dy = -1; dy <= 1; dy++) for (let dx = -1; dx <= 1; dx++) {
        const nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
        const k = ny * W + nx; if (lab[k] === -1 && layer.data[k * 4 + 3] > 0) { lab[k] = id; st.push(k); }
      }
    }
    sizes.push(n);
  }
  let best = 0; for (let i = 1; i < sizes.length; i++) if (sizes[i] > sizes[best]) best = i;
  for (let k = 0; k < W * H; k++) if (lab[k] !== best) layer.data[k * 4 + 3] = 0;
}

/** Delik piksellerini en yakın geçerli pikselin aynası ile doldur (keçe dokusu korunur). */
function inpaint(layer, hole) {
  const W = layer.w, H = layer.h;
  const src = new Int32Array(W * H).fill(-1);
  let q = [];
  for (let k = 0; k < W * H; k++) {
    if (!hole[k]) continue;
    const x = k % W, y = (k / W) | 0;
    for (const [dx, dy] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) {
      const nk = (y + dy) * W + (x + dx);
      if (!hole[nk] && layer.data[nk * 4 + 3] >= 200) { src[k] = nk; q.push(k); break; }
    }
  }
  const seen = new Uint8Array(W * H); for (const k of q) seen[k] = 1;
  while (q.length) {
    const nq = [];
    for (const k of q) {
      const x = k % W, y = (k / W) | 0;
      for (const [dx, dy] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) {
        const nk = (y + dy) * W + (x + dx);
        if (hole[nk] && !seen[nk]) { seen[nk] = 1; src[nk] = src[k]; nq.push(nk); }
      }
    }
    q = nq;
  }
  for (let k = 0; k < W * H; k++) {
    if (!hole[k] || src[k] < 0) continue;
    const b = src[k]; const bx = b % W, by = (b / W) | 0, x = k % W, y = (k / W) | 0;
    let rx = 2 * bx - x, ry = 2 * by - y;
    let rk = ry * W + rx;
    if (rx < 0 || ry < 0 || rx >= W || ry >= H || hole[rk] || layer.data[rk * 4 + 3] < 200) rk = b;
    layer.data.copy(layer.data, k * 4, rk * 4, rk * 4 + 4);
    layer.data[k * 4 + 3] = 255;
  }
}

/** Baba/Büyük: pantolonu kalçadan kesip iki bacak parçası çıkar; üst ucu kalça pivotu etrafında yuvarlat. */
function cutLegs(body, spec) {
  const res = splitLegs(body, spec);
  const W = body.w, H = body.h;
  const py = spec.pivotY;
  // gövde: kalça çizgisinin biraz altına kadar kalır (bacakların üst ucunu örter)
  const yCut = py + spec.bodyOverlap;
  for (let y = yCut; y < H; y++) for (let x = 0; x < W; x++) body.data[(y * W + x) * 4 + 3] = 0;
  // kesik kenarı 2 px yumuşat
  for (let x = 0; x < W; x++) for (let d = 1; d <= 2; d++) {
    const k = (yCut - d) * W + x; if (body.data[k * 4 + 3]) body.data[k * 4 + 3] = Math.round(body.data[k * 4 + 3] * (d / 3 + 0.33));
  }
  return res;
}

/**
 * Ofis: pantolon gövdeden ayrı tek parça (iki bacak üstte birleşik). Bacaklara bölünür ve
 * gövdenin altına girecek kadar yukarı kaydırılır (lift px) ki gövdeyle pantolon arasındaki boşluk kapansın.
 */
function cutPants(img, lab, spec) {
  const id = findComponentAt(img, lab, spec.at);
  if (id < 0) throw new Error('pantolon bileşeni bulunamadı');
  const pants = layerFromLabel(img, lab, id);
  const res = splitLegs(pants, spec);
  res.compId = id;
  return res;
}

/** Birleşik pantolon katmanını apış noktasından ikiye ayırır (katmanı değiştirmez). */
function splitLegs(body, spec) {
  const W = body.w, H = body.h;
  const runs = (y) => {
    const r = []; let s = -1;
    for (let x = 0; x < W; x++) { const a = body.data[(y * W + x) * 4 + 3] >= 128; if (a && s < 0) s = x; if (!a && s >= 0) { r.push([s, x - 1]); s = -1; } }
    return r;
  };
  // apış noktası: bacak arasındaki boşluğun en üst satırı
  let crotchY = null, crotchX = null;
  for (let y = spec.crotchSearch[1]; y >= spec.crotchSearch[0]; y--) {
    const r = runs(y).filter((q) => q[1] - q[0] > 30);
    if (r.length >= 2) { crotchY = y; crotchX = (r[0][1] + r[1][0]) / 2; } else if (crotchY !== null) break;
  }
  const py = spec.pivotY;
  const row = runs(py).filter((q) => q[1] - q[0] > 30)[0];
  const hips = {
    R: { pivot: [(row[0] + crotchX) / 2, py], r: (crotchX - row[0]) / 2 },
    L: { pivot: [(crotchX + row[1]) / 2, py], r: (row[1] - crotchX) / 2 },
  };
  const legs = {};
  for (const side of ['R', 'L']) {
    const L = new Layer(W, H); const hp = hips[side];
    for (let y = Math.floor(py - hp.r); y < H; y++) for (let x = 0; x < W; x++) {
      const k = y * W + x; if (body.data[k * 4 + 3] === 0) continue;
      if (side === 'R' ? x >= crotchX : x < crotchX) continue;
      if (y < py && Math.hypot(x + 0.5 - hp.pivot[0], y + 0.5 - hp.pivot[1]) > hp.r) continue;
      body.data.copy(L.data, k * 4, k * 4, k * 4 + 4);
    }
    legs['Leg_' + side] = { layer: L, pivot: hp.pivot };
  }
  return { legs, crotch: [crotchX, crotchY] };
}

// ---------------------------------------------------------------------------
// Rig çözümü
// ---------------------------------------------------------------------------
function solveCharacter(name, cfg, srcDir) {
  const img = decode(path.join(srcDir, cfg.src));
  const { lab } = labelComponents(img);
  const parts = {};
  // 1) parçaları çıkar
  for (const [pn, ps] of Object.entries(cfg.parts)) {
    if (ps.cut) continue;
    const id = findComponentAt(img, lab, ps.at);
    if (id < 0) throw new Error(`${name}/${pn}: bileşen bulunamadı`);
    for (const other of Object.values(parts)) if (other.compId === id) throw new Error(`${name}/${pn}: aynı bileşen iki kez kullanıldı`);
    parts[pn] = { name: pn, spec: ps, layer: layerFromLabel(img, lab, id), compId: id, offset: [0, 0] };
  }
  const extraPivot = {};
  if (cfg.cutSleeves) {
    const sl = cutSleeves(img, parts.Body.layer, cfg.cutSleeves);
    for (const [pn, v] of Object.entries(sl)) parts[pn] = { name: pn, spec: cfg.parts[pn], layer: v.layer, offset: [0, 0] };
  }
  if (cfg.cutLegs) {
    const cl = cutLegs(parts.Body.layer, cfg.cutLegs);
    for (const [pn, v] of Object.entries(cl.legs)) { parts[pn] = { name: pn, spec: cfg.parts[pn], layer: v.layer, offset: [0, 0] }; extraPivot[pn] = v.pivot; }
  }
  const extraOffset = {};
  if (cfg.cutPants) {
    const cp = cutPants(img, lab, cfg.cutPants);
    for (const other of Object.values(parts)) if (other.compId === cp.compId) throw new Error(`${name}: pantolon bileşeni başka parçada kullanılmış`);
    const lift = [0, -(cfg.cutPants.lift || 0)];
    for (const [pn, v] of Object.entries(cp.legs)) {
      parts[pn] = { name: pn, spec: cfg.parts[pn], layer: v.layer, offset: [0, 0] };
      extraPivot[pn] = V.add(v.pivot, lift); extraOffset[pn] = lift;
    }
  }
  for (const p of Object.values(parts)) p.solid = p.layer.solidPoints();

  // 2) eklemleri çöz (ebeveyn önce). Hips sanal kemik.
  const bones = { Body: { pivot: null } };
  const done = new Set(['Body']);
  const order = Object.keys(cfg.parts).filter((k) => k !== 'Body');
  const pending = order.slice();
  let guard = 0;
  while (pending.length && guard++ < 100) {
    for (let i = 0; i < pending.length; i++) {
      const pn = pending[i]; const ps = cfg.parts[pn];
      const parentPart = ps.parent === 'Hips' ? 'Body' : ps.parent;
      if (!done.has(parentPart)) continue;
      const P = parts[pn]; const j = ps.joint;
      let pivot, offset;
      if (extraPivot[pn]) {
        // önceden kesilmiş (baba bacağı yerinde kalır; ofis pantolonu gövdenin altına kaydırılır)
        pivot = extraPivot[pn]; offset = extraOffset[pn] || [0, 0];
      } else if (j.type === 'fixed') {
        pivot = j.pivot; offset = [0, 0];
      } else if (j.type === 'head') {
        const body = parts[parentPart];
        // boyun ucu: gövdenin en üst pikselleri
        let top = 1e9; for (const p of body.solid) top = Math.min(top, p[1]);
        let sx = 0, c = 0; for (const p of body.solid) if (p[1] <= top + 4) { sx += p[0]; c++; }
        const neck = V.add([sx / c, top], body.offset);
        let bot = -1e9; for (const p of P.solid) bot = Math.max(bot, p[1]);
        sx = 0; c = 0; for (const p of P.solid) if (p[1] >= bot - 6) { sx += p[0]; c++; }
        const chin = [sx / c, bot];
        offset = V.sub(V.add(neck, [0, j.overlap]), chin);
        pivot = V.add(neck, [0, Math.round(j.overlap * 0.35)]);
      } else if (j.type === 'socket') {
        const g = limbGeom(P.layer);
        const ep = endPin(g, j.end || 'prox', j.k ?? 1, j.minFrac ?? 0.3);   // end: 'dist' → alt uçtan bağla (ör. yukarı kıvrık kuyruk)
        const into = parts[j.into];
        if (isInside(into.layer, into.offset, ep.pin)) {
          offset = [0, 0]; pivot = ep.pin;
        } else {
          const nn = nearestSolid(into.solid, into.offset, ep.pin);
          const dir = V.norm(V.sub(nn.p, ep.pin));
          pivot = V.add(nn.p, V.mul(dir, (j.margin ?? 0.5) * ep.hw));
          offset = V.sub(pivot, ep.pin);
        }
        P.debug = { tip: ep.tip, pin: ep.pin, depth: ep.depth };
      } else if (j.type === 'limb' || j.type === 'boot') {
        const par = parts[parentPart];
        const gp = limbGeom(par.layer);
        const pp = endPin(gp, 'dist', j.k ?? 1, j.minFrac ?? 0.3);
        const parentPin = V.add(pp.pin, par.offset);
        let childPin;
        if (j.type === 'limb') {
          const gc = limbGeom(P.layer);
          childPin = endPin(gc, 'prox', j.k ?? 1, j.minFrac ?? 0.3).pin;
        } else {
          // çizme: konç üst kenarının ortası, konç genişliğinin "inset" katı kadar aşağıda
          let top = 1e9; for (const p of P.solid) top = Math.min(top, p[1]);
          let x0 = 1e9, x1 = -1e9; for (const p of P.solid) if (p[1] <= top + 10) { x0 = Math.min(x0, p[0]); x1 = Math.max(x1, p[0]); }
          childPin = [(x0 + x1) / 2, top + (x1 - x0) * 0.5 * (j.inset ?? 0.5)];
        }
        pivot = parentPin; offset = V.sub(parentPin, childPin);
      } else throw new Error('bilinmeyen eklem ' + j.type);
      P.offset = offset; bones[pn] = { pivot };
      done.add(pn); pending.splice(i, 1); i--;
    }
  }
  if (pending.length) throw new Error(name + ': çözülemeyen eklemler ' + pending.join(','));

  // 3) Hips / Body pivotu ve kök (zemin) noktası
  const legRoots = [cfg.chains.legR[0], cfg.chains.legL[0]].filter(Boolean);
  let hips;
  const bodyB = parts.Body.layer.bbox();
  if (legRoots.length === 2) {
    const a = bones[legRoots[0]].pivot, b = bones[legRoots[1]].pivot;
    hips = [(a[0] + b[0]) / 2, (a[1] + b[1]) / 2];
  } else {
    let sx = 0; for (const p of parts.Body.solid) sx += p[0];
    hips = [sx / parts.Body.solid.length, bodyB.y1 - 0.06 * (bodyB.y1 - bodyB.y0)];
  }
  bones.Body.pivot = hips; bones.Hips = { pivot: hips };
  let groundY = -1e9;
  for (const p of Object.values(parts)) { const bb = p.layer.bbox(); groundY = Math.max(groundY, bb.y1 + 1 + p.offset[1]); }
  const root = legRoots.length === 2 ? [hips[0], groundY] : [hips[0], groundY];

  // dört ayaklı: yatma pozu için kalçanın inmesi gereken miktar (gövdenin alt ucu zemine ~8 px kalana kadar)
  const lyingDrop = cfg.kind === "quadruped" ? Math.max(0, groundY - (bodyB.y1 + 1 + parts.Body.offset[1]) - 8) : 0;
  return { name, cfg, img, parts, bones, root, hips, lyingDrop };
}

// ---------------------------------------------------------------------------
// Çıktılar
// ---------------------------------------------------------------------------
function guidFor(key) { return crypto.createHash('md5').update('catnip-karakterler:' + key).digest('hex'); }

function spriteMeta(guid, pivot, ppu) {
  return `fileFormatVersion: 2
guid: ${guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 1
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 9
  spritePivot: {x: ${pivot[0].toFixed(5)}, y: ${pivot[1].toFixed(5)}}
  spritePixelsToUnits: ${ppu}
  spriteBorder: {x: 0, y: 0, z: 0, w: 0}
  spriteGenerateFallbackPhysicsShape: 0
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 8
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 1
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData:
    physicsShape: []
    bones: []
    spriteID: ${guidFor('sprite:' + guid)}
    internalID: 0
    vertices: []
    indices:
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {}
  mipmapLimitGroupName:
  pSDRemoveMatte: 0
  userData:
  assetBundleName:
  assetBundleVariant:
`;
}

function writeOutputs(res, outRoot) {
  const { name, cfg, parts, bones, root } = res;
  const dir = path.join(outRoot, name);
  fs.mkdirSync(dir, { recursive: true });
  const ppu = cfg.ppu;
  const toUnity = (p) => [+((p[0] - root[0]) / ppu).toFixed(5), +((root[1] - p[1]) / ppu).toFixed(5)];
  const rig = {
    character: name, displayName: cfg.display, pixelsPerUnit: ppu, seated: !!cfg.seated, kind: cfg.kind || 'human',
    bones: [], chains: cfg.chains,
  };
  if (res.lyingDrop) rig.lyingDrop = +(res.lyingDrop / ppu).toFixed(5);
  rig.bones.push({ name: 'Hips', parent: '', sprite: '', order: 0, position: toUnity(bones.Hips.pivot), tip: toUnity(bones.Hips.pivot), pivot: [0.5, 0.5] });
  const names = ['Body', ...Object.keys(cfg.parts).filter((k) => k !== 'Body')];
  for (const pn of names) {
    const P = parts[pn]; const ps = cfg.parts[pn];
    const bb = P.layer.bbox(); const pad = 2;
    const x0 = Math.max(0, bb.x0 - pad), y0 = Math.max(0, bb.y0 - pad);
    const x1 = Math.min(P.layer.w - 1, bb.x1 + pad), y1 = Math.min(P.layer.h - 1, bb.y1 + pad);
    const w = x1 - x0 + 1, h = y1 - y0 + 1;
    const buf = Buffer.alloc(w * h * 4);
    for (let y = 0; y < h; y++) P.layer.data.copy(buf, y * w * 4, ((y0 + y) * P.layer.w + x0) * 4, ((y0 + y) * P.layer.w + x1 + 1) * 4);
    // renk sızmasını önle: tamamen saydam piksellerin RGB'sini en yakın opak renkle doldur
    bleed(buf, w, h);
    const pivotWorld = bones[pn].pivot;
    const pivotLocal = V.sub(pivotWorld, P.offset); // parça görüntüsündeki eklem noktası
    const pv = [(pivotLocal[0] - x0) / w, (y0 + h - pivotLocal[1]) / h];
    const file = pn + '.png';
    encode(path.join(dir, file), w, h, buf);
    fs.writeFileSync(path.join(dir, file + '.meta'), spriteMeta(guidFor(name + '/' + file), pv, ppu));
    // gizmo ucu: uzvun distal ucu
    let tip;
    if (pn === 'Body') { const t = P.solid.reduce((a, p) => (p[1] < a[1] ? p : a), [0, 1e9]); tip = V.add(t, P.offset); }
    else if (pn === 'Head') { const t = P.solid.reduce((a, p) => (p[1] < a[1] ? p : a), [0, 1e9]); tip = V.add([V.sub(pivotWorld, P.offset)[0], t[1]], P.offset); }
    else {
      // pivottan en uzak opak nokta (uzvun ucu)
      let best = null, bd = -1; const pl = pivotLocal;
      for (const p of P.solid) { const d = (p[0] - pl[0]) ** 2 + (p[1] - pl[1]) ** 2; if (d > bd) { bd = d; best = p; } }
      tip = V.add(best, P.offset);
    }
    rig.bones.push({
      name: pn, parent: ps.parent || 'Hips', sprite: file, order: ps.order,
      position: toUnity(pivotWorld), tip: toUnity(tip), pivot: [+pv[0].toFixed(5), +pv[1].toFixed(5)],
    });
  }
  fs.writeFileSync(path.join(dir, name + '_rig.json'), JSON.stringify(rig, null, 2));
  return rig;
}

function bleed(buf, w, h) {
  const filled = new Uint8Array(w * h); let q = [];
  for (let k = 0; k < w * h; k++) if (buf[k * 4 + 3] > 0) { filled[k] = 1; q.push(k); }
  for (let it = 0; it < 4 && q.length; it++) {
    const nq = [];
    for (const k of q) {
      const x = k % w, y = (k / w) | 0;
      for (const [dx, dy] of [[1, 0], [-1, 0], [0, 1], [0, -1]]) {
        const nx = x + dx, ny = y + dy; if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
        const nk = ny * w + nx; if (filled[nk]) continue;
        filled[nk] = 1; buf[nk * 4] = buf[k * 4]; buf[nk * 4 + 1] = buf[k * 4 + 1]; buf[nk * 4 + 2] = buf[k * 4 + 2]; buf[nk * 4 + 3] = 0; nq.push(nk);
      }
    }
    q = nq;
  }
}

// ---------------------------------------------------------------------------
// Önizleme (rig'i poz verip çizer) – yalnızca doğrulama için
// ---------------------------------------------------------------------------
function renderPose(res, pose, opts = {}) {
  const { parts, bones, cfg } = res;
  const W = res.img.w, H = res.img.h;
  const canvas = Buffer.alloc(W * H * 4);
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) { const k = (y * W + x) * 4; const c = ((x >> 4) + (y >> 4)) & 1 ? 235 : 215; canvas[k] = c; canvas[k + 1] = c; canvas[k + 2] = c; canvas[k + 3] = 255; }
  // dünya dönüşümleri: her kemik için (açı, pivot) zinciri
  const parentOf = (pn) => (pn === 'Hips' ? null : pn === 'Body' ? 'Hips' : (cfg.parts[pn].parent || 'Hips'));
  const world = {};
  const getW = (pn) => {
    if (world[pn]) return world[pn];
    const par = parentOf(pn); const ang = ((pose[pn] || 0) * Math.PI) / 180; // görüntü uzayında saat yönü + (y aşağı)
    const piv = bones[pn].pivot;
    let M;
    const R = [Math.cos(ang), -Math.sin(ang), Math.sin(ang), Math.cos(ang)];
    // local: p' = R (p - piv) + piv
    const local = { a: R[0], b: R[1], c: R[2], d: R[3], tx: piv[0] - (R[0] * piv[0] + R[1] * piv[1]), ty: piv[1] - (R[2] * piv[0] + R[3] * piv[1]) };
    if (par) { const P = getW(par); M = mulM(P, local); } else M = local;
    if (pn === 'Hips' && pose.hipsDY) M = mulM({ a: 1, b: 0, c: 0, d: 1, tx: 0, ty: pose.hipsDY }, M);
    world[pn] = M; return M;
  };
  const list = Object.keys(parts).sort((a, b) => cfg.parts[a].order - cfg.parts[b].order);
  for (const pn of list) {
    const P = parts[pn]; const M = mulM(getW(pn), { a: 1, b: 0, c: 0, d: 1, tx: P.offset[0], ty: P.offset[1] });
    const inv = invM(M); const bb = P.layer.bbox();
    const corners = [[bb.x0, bb.y0], [bb.x1 + 1, bb.y0], [bb.x0, bb.y1 + 1], [bb.x1 + 1, bb.y1 + 1]].map((p) => apply(M, p));
    const cx0 = Math.max(0, Math.floor(Math.min(...corners.map((c) => c[0])))), cx1 = Math.min(W - 1, Math.ceil(Math.max(...corners.map((c) => c[0]))));
    const cy0 = Math.max(0, Math.floor(Math.min(...corners.map((c) => c[1])))), cy1 = Math.min(H - 1, Math.ceil(Math.max(...corners.map((c) => c[1]))));
    for (let y = cy0; y <= cy1; y++) for (let x = cx0; x <= cx1; x++) {
      const s = apply(inv, [x + 0.5, y + 0.5]);
      const col = sampleBilinear(P.layer, s[0] - 0.5, s[1] - 0.5); if (!col || col[3] <= 0) continue;
      const a = col[3] / 255, k = (y * W + x) * 4;
      for (let c = 0; c < 3; c++) canvas[k + c] = Math.round(col[c] * a + canvas[k + c] * (1 - a));
    }
  }
  if (opts.markers) {
    for (const pn of Object.keys(bones)) {
      const par = parentOf(pn) || 'Hips';
      const p = apply(getW(par), bones[pn].pivot);
      dot(canvas, W, H, p, 5, [255, 0, 0]);
    }
  }
  return { w: W, h: H, data: canvas };
}
function mulM(A, B) { return { a: A.a * B.a + A.b * B.c, b: A.a * B.b + A.b * B.d, c: A.c * B.a + A.d * B.c, d: A.c * B.b + A.d * B.d, tx: A.a * B.tx + A.b * B.ty + A.tx, ty: A.c * B.tx + A.d * B.ty + A.ty }; }
function invM(M) { const det = M.a * M.d - M.b * M.c; const a = M.d / det, b = -M.b / det, c = -M.c / det, d = M.a / det; return { a, b, c, d, tx: -(a * M.tx + b * M.ty), ty: -(c * M.tx + d * M.ty) }; }
function apply(M, p) { return [M.a * p[0] + M.b * p[1] + M.tx, M.c * p[0] + M.d * p[1] + M.ty]; }
function sampleBilinear(L, x, y) {
  const x0 = Math.floor(x), y0 = Math.floor(y), fx = x - x0, fy = y - y0; const out = [0, 0, 0, 0]; let aw = 0;
  for (const [dx, dy, wgt] of [[0, 0, (1 - fx) * (1 - fy)], [1, 0, fx * (1 - fy)], [0, 1, (1 - fx) * fy], [1, 1, fx * fy]]) {
    const xx = x0 + dx, yy = y0 + dy; if (xx < 0 || yy < 0 || xx >= L.w || yy >= L.h) continue;
    const k = (yy * L.w + xx) * 4; const a = L.data[k + 3] * wgt;
    out[0] += L.data[k] * a; out[1] += L.data[k + 1] * a; out[2] += L.data[k + 2] * a; out[3] += a; aw += a;
  }
  if (aw <= 0) return null; return [out[0] / aw, out[1] / aw, out[2] / aw, out[3]];
}
function dot(buf, W, H, p, r, col) {
  for (let y = Math.floor(p[1] - r); y <= p[1] + r; y++) for (let x = Math.floor(p[0] - r); x <= p[0] + r; x++) {
    if (x < 0 || y < 0 || x >= W || y >= H || Math.hypot(x - p[0], y - p[1]) > r) continue;
    const k = (y * W + x) * 4; buf[k] = col[0]; buf[k + 1] = col[1]; buf[k + 2] = col[2];
  }
}
function cropImage(im, x0, y0, x1, y1, scale) {
  const W = Math.round((x1 - x0) * scale), H = Math.round((y1 - y0) * scale); const o = Buffer.alloc(W * H * 4);
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
    const sx = Math.min(im.w - 1, Math.max(0, Math.floor(x0 + x / scale))), sy = Math.min(im.h - 1, Math.max(0, Math.floor(y0 + y / scale)));
    im.data.copy(o, (y * W + x) * 4, (sy * im.w + sx) * 4, (sy * im.w + sx) * 4 + 4);
  }
  return { w: W, h: H, data: o };
}
function hconcat(ims) {
  const W = ims.reduce((s, i) => s + i.w, 0), H = Math.max(...ims.map((i) => i.h)); const o = Buffer.alloc(W * H * 4, 255); let ox = 0;
  for (const im of ims) { for (let y = 0; y < im.h; y++) im.data.copy(o, (y * W + ox) * 4, y * im.w * 4, (y + 1) * im.w * 4); ox += im.w; }
  return { w: W, h: H, data: o };
}

// Önizleme pozları (görüntü uzayında derece, + = saat yönü). R kolu ekranın solunda.
function previewPoses(res) {
  const c = res.cfg.chains; const P = [];
  P.push({ label: 'rest', pose: {} });
  if (res.cfg.kind === 'quadruped') {
    // görüntü uzayı: + = saat yönü. Baş solda → Body +açı = burun yukarı, -açı = burun aşağı.
    P.push({ label: 'walk-a', pose: { Leg_F: 22, Leg_B: -22 } });
    P.push({ label: 'walk-b', pose: { Leg_F: -22, Leg_B: 22 } });
    P.push({ label: 'eat', pose: { Body: -7 } });
    P.push({ label: 'lying', pose: { Leg_F: -88, Leg_B: -88, hipsDY: res.lyingDrop || 0 } });
    return P;
  }
  const out = (side) => (side === 'R' ? 1 : -1); // görüntü uzayında dışa doğru (R ekranın solunda: saat yönü = dışa)
  const arms = (sh, el) => { const o = {}; for (const s of ['R', 'L']) { const ch = c['arm' + s]; if (ch[0]) o[ch[0]] = out(s) * sh; if (ch[1]) o[ch[1]] = out(s) * el; } return o; };
  P.push({ label: 'arms-out', pose: Object.assign(arms(55, 35), { Head: 6 }) });
  P.push({ label: 'arms-in', pose: Object.assign(arms(-20, -60), { Body: -4, Head: -6 }) });
  const legs = {}; for (const s of ['R', 'L']) { const ch = c['leg' + s]; if (!ch.length) continue; const sign = s === 'R' ? 1 : 0; if (!sign) continue; legs[ch[0]] = out(s) * 18; if (ch.length === 3) { legs[ch[1]] = -out(s) * 35; legs[ch[2]] = out(s) * 17; } else if (ch.length === 2) legs[ch[1]] = -out(s) * 18; }
  if (Object.keys(legs).length) P.push({ label: 'march', pose: Object.assign({}, legs, arms(-8, -15), { Body: 3 }) });
  const wave = {}; const r = c.armR; if (r[0]) wave[r[0]] = 135; if (r[1]) wave[r[1]] = 30; P.push({ label: 'wave', pose: wave });
  return P;
}

// ---------------------------------------------------------------------------
function main() {
  const args = process.argv.slice(2);
  let preview = null; let srcArg = null; let outArg = null; const only = [];
  for (let i = 0; i < args.length; i++) { if (args[i] === '--preview') preview = args[++i]; else if (args[i] === '--src') srcArg = args[++i]; else if (args[i] === '--out') outArg = args[++i]; else only.push(args[i]); }
  const srcDir = srcArg ? path.resolve(srcArg) : path.resolve(__dirname, '..');
  const outRoot = outArg ? path.resolve(outArg) : path.join(srcDir, 'Parcalar');
  const names = only.length ? only : Object.keys(CHARACTERS);
  for (const name of names) {
    const cfg = CHARACTERS[name]; if (!cfg) throw new Error('bilinmeyen karakter ' + name);
    const res = solveCharacter(name, cfg, srcDir);
    const rig = writeOutputs(res, outRoot);
    const hgt = (Math.max(...rig.bones.map((b) => Math.max(b.position[1], b.tip[1])))).toFixed(2);
    console.log(`${name}: ${rig.bones.length} kemik, ~${hgt} m yükseklik`);
    if (preview) {
      fs.mkdirSync(preview, { recursive: true });
      const all = previewPoses(res).map(({ pose }, i) => {
        const im = renderPose(res, pose, { markers: i === 0 });
        const bb = [Infinity, Infinity, -Infinity, -Infinity];
        for (const p of Object.values(res.parts)) { const b = p.layer.bbox(); bb[0] = Math.min(bb[0], b.x0 + p.offset[0]); bb[1] = Math.min(bb[1], b.y0 + p.offset[1]); bb[2] = Math.max(bb[2], b.x1 + p.offset[0]); bb[3] = Math.max(bb[3], b.y1 + p.offset[1]); }
        return cropImage(im, Math.max(0, bb[0] - 260), Math.max(0, bb[1] - 60), Math.min(im.w, bb[2] + 260), Math.min(im.h, bb[3] + 40), 0.55);
      });
      const sheet = hconcat(all);
      encode(path.join(preview, name + '_poses.png'), sheet.w, sheet.h, sheet.data);
    }
  }
}

if (require.main === module) main();
module.exports = { CHARACTERS, solveCharacter, renderPose };
