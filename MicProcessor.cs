using NAudio.Dsp;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using RNNoise.NET;

namespace InterpreterAudio;

/// Mic -> (mono, 48 kHz) -> noise cancellation -> bass/clarity EQ -> virtual cable.
public sealed class MicProcessor : IDisposable
{
    readonly WasapiCapture _capture;
    readonly WasapiOut _output;
    readonly DspStage _dsp;

    public MicProcessor(string micId, string outId)
    {
        _capture = new WasapiCapture(AudioDevices.Open(micId), true, 20);
        var buffered = new BufferedWaveProvider(_capture.WaveFormat)
        {
            DiscardOnBufferOverflow = true,
            BufferDuration = TimeSpan.FromMilliseconds(150),
            ReadFully = true
        };
        _capture.DataAvailable += (_, e) => buffered.AddSamples(e.Buffer, 0, e.BytesRecorded);

        ISampleProvider mono = new MonoMix(buffered.ToSampleProvider());
        ISampleProvider at48k = new WdlResamplingSampleProvider(mono, 48000);
        _dsp = new DspStage(at48k);

        var stereo = new MonoToStereoSampleProvider(_dsp);
        _output = new WasapiOut(AudioDevices.Open(outId), AudioClientShareMode.Shared, true, 40);
        _output.Init(stereo.ToWaveProvider());
    }

    public bool Noise { set => _dsp.Noise = value; }
    public float BassDb { set => _dsp.BassDb = value; }
    public float ClarityDb { set => _dsp.ClarityDb = value; }
    public float VolumeDb { set => _dsp.VolumeDb = value; }
    public float ReadPeak() => _dsp.TakePeak();

    public void Start() { _capture.StartRecording(); _output.Play(); }

    public void Dispose()
    {
        try { _capture.StopRecording(); } catch { }
        try { _output.Stop(); } catch { }
        _capture.Dispose();
        _output.Dispose();
        _dsp.Dispose();
    }

    // Averages all channels into one.
    sealed class MonoMix : ISampleProvider
    {
        readonly ISampleProvider _src; float[] _tmp = new float[0];
        public MonoMix(ISampleProvider src) { _src = src; WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(src.WaveFormat.SampleRate, 1); }
        public WaveFormat WaveFormat { get; }
        public int Read(float[] buffer, int offset, int count)
        {
            int ch = _src.WaveFormat.Channels;
            if (_tmp.Length < count * ch) _tmp = new float[count * ch];
            int got = _src.Read(_tmp, 0, count * ch) / ch;
            for (int i = 0; i < got; i++)
            {
                float s = 0;
                for (int c = 0; c < ch; c++) s += _tmp[i * ch + c];
                buffer[offset + i] = s / ch;
            }
            return got;
        }
    }

    sealed class DspStage : ISampleProvider, IDisposable
    {
        const int Frame = 480;               // RNNoise works on 10 ms frames at 48 kHz
        const float RnnoiseScale = 32768f;   // RNNoise expects 16-bit-range floats (see README if audio sounds wrong)
        readonly ISampleProvider _src;
        readonly Denoiser _dn = new();
        readonly float[] _in = new float[Frame], _out = new float[Frame];
        int _pos = Frame;
        readonly BiQuadFilter _hp = BiQuadFilter.HighPassFilter(48000, 90, 0.707f);
        BiQuadFilter _shelf = BiQuadFilter.LowShelf(48000, 150, 1f, 0);
        BiQuadFilter _pres = BiQuadFilter.PeakingEQ(48000, 3000, 1f, 0);
        float _bass = float.NaN, _clar = float.NaN;
        volatile float _peak;

        public volatile bool Noise = true;
        public volatile float BassDb, ClarityDb, VolumeDb;
        public WaveFormat WaveFormat { get; } = WaveFormat.CreateIeeeFloatWaveFormat(48000, 1);

        public DspStage(ISampleProvider src) { _src = src; }
        public float TakePeak() { float p = _peak; _peak = 0; return p; }
        public void Dispose() => _dn.Dispose();

        public int Read(float[] buffer, int offset, int count)
        {
            int w = 0;
            while (w < count)
            {
                if (_pos >= Frame) { FillFrame(); _pos = 0; }
                int n = Math.Min(count - w, Frame - _pos);
                Array.Copy(_out, _pos, buffer, offset + w, n);
                _pos += n; w += n;
            }
            return count;
        }

        void FillFrame()
        {
            int got = 0;
            while (got < Frame)
            {
                int r = _src.Read(_in, got, Frame - got);
                if (r == 0) { Array.Clear(_in, got, Frame - got); break; }
                got += r;
            }

            if (_bass != BassDb) { _bass = BassDb; _shelf = BiQuadFilter.LowShelf(48000, 150, 1f, _bass); }
            if (_clar != ClarityDb) { _clar = ClarityDb; _pres = BiQuadFilter.PeakingEQ(48000, 3000, 1f, _clar); }

            if (Noise)
            {
                for (int i = 0; i < Frame; i++) _in[i] *= RnnoiseScale;
                _dn.Denoise(_in.AsSpan());
                for (int i = 0; i < Frame; i++) _in[i] /= RnnoiseScale;
            }

            float gain = MathF.Pow(10f, VolumeDb / 20f), pk = _peak;
            for (int i = 0; i < Frame; i++)
            {
                float s = _hp.Transform(_in[i]);
                s = _shelf.Transform(s);
                s = _pres.Transform(s);
                s = Math.Clamp(s * gain, -1f, 1f);
                _out[i] = s;
                float a = MathF.Abs(s); if (a > pk) pk = a;
            }
            _peak = pk;
        }
    }
}
