using DigisensusRecorder.Audio;
using DigisensusRecorder.Capture;

return args.FirstOrDefault() switch
{
    "streams" => Streams(),
    "detect" => Detect(args),
    "titles" => Titles(args),
    "record" => Record(args),
    "repeat" => Repeat(args),
    "selftest" => SelfTest(args),
    "tone" => Tone(args),
    "play" => Play(args),
    "measure" => Measure(args),
    "slice" => Slice(args),
    _ => Usage(),
};

static int Usage()
{
    Console.WriteLine("recorder-probe streams");
    Console.WriteLine("recorder-probe detect [seconds]");
    Console.WriteLine("recorder-probe titles <binary>");
    Console.WriteLine("recorder-probe record <binary|system|whole> <seconds> <file.wav>");
    Console.WriteLine("recorder-probe repeat <binary|system|whole> <seconds> <times> <file.wav>");
    Console.WriteLine("recorder-probe selftest <file.wav> [whole]");
    Console.WriteLine("recorder-probe tone <frequency> <seconds>");
    Console.WriteLine("recorder-probe play <frequency> <seconds>");
    Console.WriteLine("recorder-probe measure <file.wav> <frequency>...");
    return 2;
}

static int Streams()
{
    Console.WriteLine($"Linux {Environment.OSVersion.Version}, {System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}");
    Console.WriteLine("Microphones:");
    foreach (var microphone in Microphones.All())
    {
        Console.WriteLine($"  {(microphone.IsDefault ? "*" : " ")} {microphone.Name}  [{microphone.Id}]");
    }
    Console.WriteLine("Using a microphone:");
    foreach (var session in MicrophoneUse.Sessions())
    {
        Console.WriteLine($"  pid {session.ProcessId} {session.Binary} \"{session.ApplicationName}\" \"{session.MediaName}\" on {session.Device}{(session.IsActive ? "" : " (paused)")}");
    }
    return 0;
}

static int Detect(string[] args)
{
    var seconds = args.Length > 1 ? double.Parse(args[1]) : 0;
    var until = DateTime.UtcNow.AddSeconds(seconds);
    DetectedCall? last = null;
    var first = true;
    do
    {
        var call = CallDetector.CurrentCalls().FirstOrDefault();
        if (first || call != last)
        {
            Console.WriteLine(call is null ? "no call" : $"call: {call.Label} ({call.Identity.Usual?.ToString() ?? "Ask"}) from {call.Source}");
            last = call;
            first = false;
        }
        if (seconds > 0) Thread.Sleep(250);
    }
    while (DateTime.UtcNow < until);
    return 0;
}

static int Titles(string[] args)
{
    if (args.Length < 2) return Usage();
    var asked = System.Diagnostics.Stopwatch.StartNew();
    var titles = CallDetector.PageTitles(args[1]);
    Console.WriteLine($"{titles.Count} page title(s) of {args[1]} after {asked.ElapsedMilliseconds} ms");
    foreach (var title in titles) Console.WriteLine($"  \"{title}\" -> {CallDetector.LabelForWindowTitles([title]) ?? "no meeting"}");
    return 0;
}

static int Record(string[] args)
{
    if (args.Length < 4) return Usage();
    var seconds = double.Parse(args[2]);
    using var engine = new CaptureEngine();
    engine.OnFailure = error => Console.WriteLine("failure: " + error.Message);
    AudioSource source = args[1] == "system" ? new AudioSource.SystemAudio() : new AudioSource.Application(0, args[1]);
    var started = System.Diagnostics.Stopwatch.StartNew();
    engine.Start(source, null, args[3], autoBalance: false, removeCrosstalk: false, wholeSystem: args[1] == "whole");
    Console.WriteLine($"started in {started.ElapsedMilliseconds} ms");
    var heard = new HashSet<string>();
    while (started.Elapsed.TotalSeconds < seconds)
    {
        foreach (var statistics in engine.Statistics.Where(statistics => statistics.Frames > 0 && heard.Add(statistics.Name)))
        {
            Console.WriteLine($"first sound from {statistics.Name} after {started.ElapsedMilliseconds} ms");
        }
        Thread.Sleep(10);
    }
    Report(engine);
    engine.Stop();
    return 0;
}

static int Repeat(string[] args)
{
    if (args.Length < 5) return Usage();
    var seconds = double.Parse(args[2]);
    var clock = System.Diagnostics.Stopwatch.StartNew();
    for (var round = 1; round <= int.Parse(args[3]); round++)
    {
        var at = $"{clock.Elapsed.TotalSeconds,5:0.0} s round {round}:";
        try
        {
            var call = CallDetector.CurrentCalls().FirstOrDefault();
            var microphones = Microphones.All();
            Console.WriteLine($"{at} {microphones.Count} microphone(s), {(call is null ? "no call" : $"call {call.Label}")}");
            using var engine = new CaptureEngine();
            Exception? failure = null;
            engine.OnFailure = error => failure ??= error;
            AudioSource source = args[1] == "system" ? new AudioSource.SystemAudio() : new AudioSource.Application(0, args[1]);
            engine.Start(source, null, args[4], autoBalance: false, removeCrosstalk: false, wholeSystem: args[1] == "whole");
            var began = clock.Elapsed;
            while (failure is null && (clock.Elapsed - began).TotalSeconds < seconds) Thread.Sleep(20);
            if (failure is not null) Console.WriteLine($"{clock.Elapsed.TotalSeconds,5:0.0} s failure after {(clock.Elapsed - began).TotalSeconds:0.0} s: {failure.Message}");
            Report(engine);
            var stopping = clock.Elapsed;
            engine.Stop();
            Console.WriteLine($"{clock.Elapsed.TotalSeconds,5:0.0} s stopped in {(clock.Elapsed - stopping).TotalMilliseconds:0} ms");
        }
        catch (Exception error) when (AudioFailure.Is(error))
        {
            Console.WriteLine($"{clock.Elapsed.TotalSeconds,5:0.0} s could not record: {error.Message}");
            Thread.Sleep(TimeSpan.FromSeconds(1));
        }
    }
    Console.WriteLine($"{clock.Elapsed.TotalSeconds,5:0.0} s threads {System.Diagnostics.Process.GetCurrentProcess().Threads.Count}");
    return 0;
}

static int SelfTest(string[] args)
{
    if (args.Length < 2) return Usage();
    var late = args.Contains("late");
    var fresh = args.Contains("fresh");
    TonePlayer? player = fresh ? null : new TonePlayer();
    using var engine = new CaptureEngine();
    engine.OnFailure = error => Console.WriteLine("failure: " + error.Message);
    if (!late) player?.Start();
    engine.StartTest(null, args[1], wholeSystem: args.Contains("whole"));
    var clock = System.Diagnostics.Stopwatch.StartNew();
    var playing = false;
    var line = "";
    while (clock.ElapsedMilliseconds < 2800)
    {
        if (!playing && clock.ElapsedMilliseconds >= 300)
        {
            playing = true;
            player ??= new TonePlayer();
            player.Start();
            player.Play(Tones.Tone(1000, 0.3, 1.5));
        }
        Thread.Sleep(100);
        line += " " + string.Join("/", engine.Statistics.Select(statistics => (statistics.Frames * 10 / statistics.SampleRate).ToString()));
    }
    Console.WriteLine("tenths of a second heard, every 100 ms (app/microphone):" + line);
    Report(engine);
    engine.Stop();
    player?.Dispose();
    return 0;
}

static int Tone(string[] args)
{
    if (args.Length < 3) return Usage();
    using var player = new TonePlayer();
    player.Start();
    player.Play(Tones.Tone(double.Parse(args[1]), 0.3, 1), looping: true);
    Thread.Sleep(TimeSpan.FromSeconds(double.Parse(args[2])));
    player.Stop();
    return 0;
}

static int Play(string[] args)
{
    if (args.Length < 3) return Usage();
    var device = new PulseOutputDevice();
    device.Open();
    device.Start();
    var mono = Tones.Tone(double.Parse(args[1]), 0.3, 0.05);
    var stereo = new float[mono.Length * 2];
    for (var frame = 0; frame < mono.Length; frame++) stereo[frame * 2] = stereo[frame * 2 + 1] = mono[frame];
    var until = DateTime.UtcNow.AddSeconds(double.Parse(args[2]));
    var most = 0;
    while (DateTime.UtcNow < until)
    {
        var queued = device.QueuedFrames();
        most = Math.Max(most, queued);
        if (Math.Min(device.Capacity, AudioOutput.MostQueuedFrames) - queued >= mono.Length) device.Write(stereo);
        else Thread.Sleep(5);
    }
    Console.WriteLine($"capacity {device.Capacity} frames, most queued {most}");
    device.Stop();
    device.Close();
    return 0;
}

static int Measure(string[] args)
{
    if (args.Length < 3) return Usage();
    using var reader = new WavReader(args[1]);
    var samples = new float[reader.Frames * reader.Channels];
    var frames = reader.Read(samples);
    Console.WriteLine($"{frames / (double)reader.SampleRate:0.00} s, {reader.Channels} channels");
    foreach (var text in args.Skip(2))
    {
        var frequency = double.Parse(text);
        var line = $"{frequency,6:0} Hz";
        for (var channel = 0; channel < reader.Channels; channel++)
        {
            line += $"  {(channel == 0 ? "left" : "right")} {Level(samples, reader.Channels, channel, frames, frequency, reader.SampleRate),7:0.0000}";
        }
        Console.WriteLine(line);
    }
    return 0;
}

static int Slice(string[] args)
{
    if (args.Length < 5) return Usage();
    using var reader = new WavReader(args[1]);
    var samples = new float[reader.Frames * reader.Channels];
    var frames = reader.Read(samples);
    var from = (int)(double.Parse(args[2]) * reader.SampleRate);
    var count = Math.Min((int)(double.Parse(args[3]) * reader.SampleRate), frames - from);
    if (count <= 0)
    {
        Console.WriteLine("past the end");
        return 0;
    }
    var part = samples.AsSpan(from * reader.Channels, count * reader.Channels).ToArray();
    Console.WriteLine(string.Join("  ", args.Skip(4).Select(text =>
        $"{text} Hz left {Level(part, reader.Channels, 0, count, double.Parse(text), reader.SampleRate):0.000} right {Level(part, reader.Channels, 1, count, double.Parse(text), reader.SampleRate):0.000}")));
    return 0;
}

static double Level(float[] samples, int channels, int channel, int frames, double frequency, int rate)
{
    double real = 0;
    double imaginary = 0;
    for (var frame = 0; frame < frames; frame++)
    {
        var phase = 2 * Math.PI * frequency * frame / rate;
        var sample = samples[frame * channels + channel];
        real += sample * Math.Cos(phase);
        imaginary += sample * Math.Sin(phase);
    }
    return frames == 0 ? 0 : 2 * Math.Sqrt(real * real + imaginary * imaginary) / frames;
}

static void Report(CaptureEngine engine)
{
    foreach (var statistics in engine.Statistics)
    {
        Console.WriteLine(
            $"{statistics.Name}: {statistics.Streams} stream(s), {statistics.Packets} packets, {statistics.Frames / (double)statistics.SampleRate:0.00} s, peak {statistics.Peak:0.000}, longest gap {statistics.LongestGap.TotalMilliseconds:0} ms");
    }
    if (engine.RecordsWholeSystem) Console.WriteLine("recorded the whole system");
}
