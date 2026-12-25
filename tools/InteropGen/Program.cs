using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using AsmResolver.DotNet;
using AssetRipper.Primitives;
using Cpp2IL.Core;
using Cpp2IL.Core.Api;
using Cpp2IL.Core.InstructionSets;
using Cpp2IL.Core.OutputFormats;
using Cpp2IL.Core.ProcessingLayers;
using Il2CppInterop.Generator;
using Il2CppInterop.Generator.Runners;
using Il2CppInterop.Common;
using LibCpp2IL;
using Microsoft.Extensions.Logging;

// usage: interopgen <libil2cpp.so> <global-metadata.dat> <unityVersion> <unityLibsDir> <outDir> [--no-xref]
//    or: interopgen --gamelibs <folder with AmongUs.GameLibs.Android's DLLs> <unityLibsDir> <outDir>
using var factory = LoggerFactory.Create(b => b.AddProvider(new ConsoleProvider()).SetMinimumLevel(LogLevel.Information));
if (args[0] == "--gamelibs")
{
    var dlls = new List<AssemblyDefinition>();
    foreach (string file in Directory.GetFiles(args[1], "*.dll")) dlls.Add(AssemblyDefinition.FromFile(file));
    Generate(dlls, null, args[2], args[3]);
    return;
}
string gameAsm = args[0], metadata = args[1], unityLibs = args[3], outDir = args[4];
UnityVersion version = UnityVersion.Parse(args[2]);
bool scanRefs = Array.IndexOf(args, "--no-xref") < 0;

Cpp2IL.Core.Logging.Logger.InfoLog += (m, s) => Console.WriteLine($"[Cpp2IL/{s}] {m.Trim()}");
Cpp2IL.Core.Logging.Logger.WarningLog += (m, s) => Console.WriteLine($"[Cpp2IL/{s}] WARN {m.Trim()}");
Cpp2IL.Core.Logging.Logger.ErrorLog += (m, s) => Console.WriteLine($"[Cpp2IL/{s}] ERROR {m.Trim()}");

InstructionSetRegistry.RegisterInstructionSet<NewArmV8InstructionSet>(DefaultInstructionSets.ARM_V8);
LibCpp2IlBinaryRegistry.RegisterBuiltInBinarySupport();

var sw = Stopwatch.StartNew();
Cpp2IlApi.RuntimeOptions ??= new Cpp2IlRuntimeArgs();
Cpp2IlApi.RuntimeOptions.LowMemoryMode = false;
Cpp2IlApi.InitializeLibCpp2Il(gameAsm, metadata, version);
var layers = new List<Cpp2IlProcessingLayer> { new AttributeInjectorProcessingLayer() };
foreach (var l in layers) l.PreProcess(Cpp2IlApi.CurrentAppContext, layers);
foreach (var l in layers) l.Process(Cpp2IlApi.CurrentAppContext);
var source = new AsmResolverDllOutputFormatDefault().BuildAssemblies(Cpp2IlApi.CurrentAppContext);
LibCpp2IlMain.Reset();
Cpp2IlApi.CurrentAppContext = null;
Console.WriteLine($"Cpp2IL done in {sw.Elapsed} ({source.Count} assemblies)");

Generate(source, scanRefs ? gameAsm : null, unityLibs, outDir);

void Generate(List<AssemblyDefinition> from, string gameAssembly, string unityLibsDir, string to)
{
    Directory.CreateDirectory(to);
    var opts = new GeneratorOptions
    {
        GameAssemblyPath = gameAssembly,
        Source = from,
        OutputDir = to,
        UnityBaseLibsDir = unityLibsDir,
        NoXrefCache = true,
        Parallel = true,
    };
    Il2CppInteropGenerator.Create(opts).AddLogger(factory.CreateLogger("Il2CppInteropGen")).AddInteropAssemblyGenerator().Run();
    Console.WriteLine($"Interop generation done; {Directory.GetFiles(to, "*.dll").Length} DLLs in {to}");
}

sealed class ConsoleProvider : ILoggerProvider
{
    public ILogger CreateLogger(string name) => new L(name);
    public void Dispose() { }
    sealed class L(string name) : ILogger
    {
        public IDisposable BeginScope<T>(T state) where T : notnull => null;
        public bool IsEnabled(LogLevel level) => level >= LogLevel.Information;
        public void Log<T>(LogLevel level, EventId id, T state, Exception ex, Func<T, Exception, string> fmt)
            => Console.WriteLine($"[{name}] {level}: {fmt(state, ex)}{(ex != null ? "\n" + ex : "")}");
    }
}
