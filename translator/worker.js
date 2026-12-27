// Runs the Bergamot engine (MPL-2.0, github.com/browsermt/bergamot-translator) in a background thread.
// Everything comes in as bytes from the page: this file never touches the network.
var Module = {};
var service = null, models = new Map(), MAX_MODELS = 2;   // two are enough for a pivot; more can run out of WASM memory

var GEMM = {
  int8_prepare_a: 'int8PrepareAFallback',
  int8_prepare_b: 'int8PrepareBFallback',
  int8_prepare_b_from_transposed: 'int8PrepareBFromTransposedFallback',
  int8_prepare_b_from_quantized_transposed: 'int8PrepareBFromQuantizedTransposedFallback',
  int8_prepare_bias: 'int8PrepareBiasFallback',
  int8_multiply_and_add_bias: 'int8MultiplyAndAddBiasFallback',
  int8_select_columns_of_b: 'int8SelectColumnsOfBFallback'
};

var CONFIG = [
  'beam-size: 1', 'normalize: 1.0', 'word-penalty: 0', 'cpu-threads: 0', 'gemm-precision: int8shiftAlphaAll',
  'skip-cost: true', 'alignment: soft', 'quiet: true', 'quiet-translation: true', 'max-length-break: 128',
  'mini-batch-words: 1024', 'workspace: 128', 'max-length-factor: 2.0', ''
].join('\n');

function init(glue, wasm) {
  return new Promise(function (resolve, reject) {
    Module.print = Module.printErr = function () { };
    Module.onAbort = function (e) { reject(new Error('engine stopped: ' + e)); };
    Module.onRuntimeInitialized = function () {
      service = new Module.BlockingService({ cacheSize: 0 });
      resolve(true);
    };
    Module.instantiateWasm = function (info, accept) {
      var gemm = {};
      Object.keys(GEMM).forEach(function (k) {
        gemm[k] = function () { return Module.asm[GEMM[k]].apply(null, arguments); };
      });
      WebAssembly.instantiate(wasm, Object.assign({}, info, { wasm_gemm: gemm }))
        .then(function (r) { accept(r.instance); }, reject);
      return {};
    };
    self.Module = Module;
    (0, eval)(glue);
  });
}

function aligned(bytes, align) {
  var m = new Module.AlignedMemory(bytes.byteLength, align);
  m.getByteArrayView().set(new Int8Array(bytes));
  return m;
}

// No lexical shortlist on purpose: without it the translations are better and just as fast.
function load(pair, f) {
  if (models.has(pair)) return true;
  while (models.size >= MAX_MODELS) {
    var old = models.keys().next().value;
    models.get(old).delete();
    models.delete(old);
  }
  var vocabs = new Module.AlignedMemoryList();
  (f.vocab ? [f.vocab] : [f.srcVocab, f.trgVocab]).forEach(function (v) { vocabs.push_back(aligned(v, 64)); });
  models.set(pair, new Module.TranslationModel(CONFIG, aligned(f.model, 256), aligned(new ArrayBuffer(0), 64), vocabs, null));
  return true;
}

// Which models of the chain still have to be sent here; the present ones are marked as recently used.
function need(chain) {
  return chain.filter(function (p) {
    var m = models.get(p);
    if (!m) return true;
    models.delete(p); models.set(p, m);
    return false;
  });
}

function translate(chain, texts) {
  var input = new Module.VectorString(), opts = new Module.VectorResponseOptions();
  texts.forEach(function (t) {
    input.push_back(t);
    opts.push_back({ alignment: false, html: false, qualityScores: false });
  });
  var list = chain.map(function (p) {
    var m = models.get(p);
    if (!m) throw new Error('model is not loaded: ' + p);
    return m;
  });
  var r = list.length > 1 ? service.translateViaPivoting(list[0], list[1], input, opts) : service.translate(list[0], input, opts);
  try { return texts.map(function (_, i) { return r.get(i).getTranslatedText(); }); }
  finally { r.delete(); input.delete(); opts.delete(); }
}

self.onmessage = async function (e) {
  var d = e.data;
  try {
    var res = d.op === 'init' ? await init(d.glue, d.wasm)
            : d.op === 'load' ? load(d.pair, d.files)
            : d.op === 'need' ? need(d.chain)
            : translate(d.chain, d.texts);
    self.postMessage({ id: d.id, result: res });
  } catch (err) {
    var m = err;
    if (typeof err === 'number') m = 'engine error ' + err;
    else if (err && err.message) m = err.message;
    self.postMessage({ id: d.id, error: String(m) });
  }
};
