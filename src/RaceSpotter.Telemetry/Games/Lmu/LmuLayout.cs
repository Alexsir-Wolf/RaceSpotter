using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

// Layout da memória compartilhada "LMU_Data" do Le Mans Ultimate, reimplementado para interoperabilidade
// a partir dos headers do SDK de plugins da Studio 397 que acompanham o jogo
// (Support/SharedMemoryInterface). Os headers não são redistribuídos. Ver docs/telemetry/lmu.md.
//
// Regras do header: as structs "V01" usam #pragma pack(4); as structs de SharedMemoryInterface.hpp
// ficam depois do pack(pop), com alinhamento padrão (8). No MSVC x64: long = 4 bytes, ponteiro = 8.
// Campos consecutivos do mesmo tipo foram agrupados em arrays fixos, o que preserva o layout.
// Os offsets nos comentários foram calculados à mão e são conferidos nos testes.
#pragma warning disable CA1051, CA1823, CS0649, IDE0051, IDE0044 // espelho de layout nativo

namespace RaceSpotter.Telemetry.Games.Lmu;

[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal struct LmuVect3
{
    public double X;
    public double Y;
    public double Z;
}

[InlineArray(3)]
internal struct LmuVect3x3
{
    private LmuVect3 _element;
}

/// <summary>TelemWheelV01: 260 bytes.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal unsafe struct LmuWheel
{
    public fixed double Doubles1[20];   // @0   suspensão…pressão (16), temperatura[3], desgaste
    public fixed byte Bytes1[20];       // @160 nome do terreno[16], tipo de superfície, furado, solto, raio
    public fixed double Doubles2[7];    // @180 deflexão vertical, Y da roda, convergência, carcaça, camada interna[3]
    public float OptimalTemp;           // @236
    public fixed byte Bytes2[20];       // @240 índice e tipo do composto, expansão[18]
}

[InlineArray(4)]
internal struct LmuWheel4
{
    private LmuWheel _element;
}

/// <summary>TelemInfoV01: 1888 bytes.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal unsafe struct LmuTelemInfo
{
    public int Id;                      // @0    mID (slot)
    public double DeltaTime;            // @4
    public double ElapsedTime;          // @12
    public int LapNumber;               // @20
    public double LapStartET;           // @24
    public fixed byte Names[128];       // @32   veículo[64], pista[64]
    public LmuVect3 Pos;                // @160  posição no mundo (m)
    public LmuVect3 LocalVel;           // @184  velocidade no referencial do carro (m/s)
    public LmuVect3 LocalAccel;         // @208
    public LmuVect3x3 Ori;              // @232  linhas da matriz de orientação
    public LmuVect3 LocalRot;           // @304
    public LmuVect3 LocalRotAccel;      // @328
    public int Gear;                    // @352
    public fixed double Doubles1[23];   // @356  motor (4), entradas brutas (4), filtradas (4), diversos (3), aero (6), combustível, rotação máx.
    public fixed byte Bytes1[12];       // @540  paradas, superaquecimento, peças soltas, faróis, amassados[8]
    public double LastImpactET;         // @552
    public double LastImpactMagnitude;  // @560
    public LmuVect3 LastImpactPos;      // @568
    public double EngineTorque;         // @592
    public int CurrentSector;           // @600
    public fixed byte Bytes2[4];        // @604  limitador, marchas, compostos dianteiro/traseiro
    public double FuelCapacity;         // @608
    public fixed byte Bytes3[44];       // @616  flaps (3), ignição, nomes dos compostos[18][18], limitador disponível, anti-stall, não usado[2]
    public float VisualSteeringWheelRange; // @660
    public double RearBrakeBias;        // @664
    public double TurboBoostPressure;   // @672
    public fixed float Floats1[4];      // @680  offset físico→gráfico[3], curso físico do volante
    public fixed double Doubles2[6];    // @696  delta best, bateria, motor elétrico (4)
    public fixed byte Bytes4[24];       // @744  estado do motor elétrico, 4 flags, 19 ajustes (TC, ABS, mapas…)
    public fixed float Floats2[7];      // @768  regen, SoC, energia virtual, 4 gaps
    public fixed byte Bytes5[52];       // @796  modelo[30], classe, campeonato, expansão[20]
    public LmuWheel4 Wheels;            // @848  4 × 260
}

/// <summary>VehicleScoringInfoV01: 584 bytes.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal unsafe struct LmuVehicleScoring
{
    public int Id;                      // @0    mID (slot)
    public fixed byte Names[96];        // @4    piloto[32], veículo[64]
    public short TotalLaps;             // @100
    public sbyte Sector;                // @102
    public sbyte FinishStatus;          // @103
    public fixed double Doubles1[11];   // @104  distância, lateral, borda, 8 tempos de setor
    public short NumPitstops;           // @192
    public short NumPenalties;          // @194
    public byte IsPlayer;               // @196
    public sbyte Control;               // @197  −1 ninguém, 0 jogador, 1 IA, 2 remoto, 3 replay
    public byte InPits;                 // @198  entre a entrada e a saída do pit
    public byte Place;                  // @199
    public fixed byte VehicleClass[32]; // @200
    public double TimeBehindNext;       // @232
    public int LapsBehindNext;          // @240
    public double TimeBehindLeader;     // @244
    public int LapsBehindLeader;        // @252
    public double LapStartET;           // @256
    public LmuVect3 Pos;                // @264
    public LmuVect3 LocalVel;           // @288
    public LmuVect3 LocalAccel;         // @312
    public LmuVect3x3 Ori;              // @336
    public LmuVect3 LocalRot;           // @408
    public LmuVect3 LocalRotAccel;      // @432
    public fixed byte Bytes1[4];        // @456  faróis, estado do pit, pontuado, fase individual
    public int Qualification;           // @460
    public double TimeIntoLap;          // @464
    public double EstimatedLapTime;     // @472
    public fixed byte Bytes2[44];       // @480  grupo do pit[24], bandeira, amarela, conta volta, na garagem, upgrades[16]
    public fixed float Floats1[3];      // @524  distância do pit, setores da melhor volta (2)
    public ulong SteamId;               // @536
    public fixed byte VehFilename[32];  // @544
    public short AttackMode;            // @576
    public byte FuelFraction;           // @578
    public byte DrsState;               // @579
    public fixed byte Expansion[4];     // @580
}

/// <summary>ScoringInfoV01: 548 bytes.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal unsafe struct LmuScoringInfo
{
    public fixed byte TrackName[64];    // @0
    public int Session;                 // @64
    public double CurrentET;            // @68
    public double EndET;                // @76
    public int MaxLaps;                 // @84
    public double LapDist;              // @88
    public long ResultsStreamPointer;   // @96   char* (sem uso fora do processo do jogo)
    public int NumVehicles;             // @104
    public byte GamePhase;              // @108  3 = volta de formação
    public sbyte YellowFlagState;       // @109
    public fixed sbyte SectorFlag[3];   // @110
    public byte StartLight;             // @113
    public byte NumRedLights;           // @114
    public byte InRealtime;             // @115  1 = pilotando (não nos menus/monitor)
    public fixed byte Names[96];        // @116  jogador[32], arquivo do jogador[64]
    public fixed double Weather[4];     // @212  nuvens, chuva, ar, pista
    public LmuVect3 Wind;               // @244
    public double MinPathWetness;       // @268
    public double MaxPathWetness;       // @276
    public byte GameMode;               // @284
    public byte IsPasswordProtected;    // @285
    public ushort ServerPort;           // @286
    public uint ServerPublicIp;         // @288
    public int MaxPlayers;              // @292
    public fixed byte ServerName[32];   // @296
    public float StartET;               // @328
    public double AvgPathWetness;       // @332
    public float SessionTimeRemaining;  // @340
    public float TimeOfDay;             // @344
    public fixed byte Bytes1[192];      // @348  setup fixo, aderência, nuvens, limites de pista (2), expansão[187]
    public long VehiclePointer;         // @540  VehicleScoringInfoV01* (sem uso fora do processo)
}

/// <summary>ApplicationStateV01: 260 bytes.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal unsafe struct LmuApplicationState
{
    public long AppWindow;              // @0    HWND
    public uint Width;                  // @8
    public uint Height;                 // @12
    public uint RefreshRate;            // @16
    public uint Windowed;               // @20
    public byte OptionsLocation;        // @24   0 menu, 1 carregando, 2 monitor, 3 na pista
    public fixed byte OptionsPage[31];  // @25
    public fixed byte Expansion[204];   // @56
}

[InlineArray(LmuSharedMemory.MaxVehicles)]
internal struct LmuVehicleScoringArray
{
    private LmuVehicleScoring _element;
}

[InlineArray(LmuSharedMemory.MaxVehicles)]
internal struct LmuTelemInfoArray
{
    private LmuTelemInfo _element;
}

/// <summary>SharedMemoryGeneric: 332 bytes (alinhamento padrão).</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct LmuGeneric
{
    public fixed uint Events[16];       // @0    SharedMemoryEvent[SME_MAX]
    public int GameVersion;             // @64
    public float FfbTorque;             // @68
    public LmuApplicationState AppInfo; // @72
}

/// <summary>SharedMemoryPathData: 5 × MAX_PATH = 1300 bytes.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct LmuPaths
{
    public fixed byte Data[1300];
}

/// <summary>SharedMemoryScoringData: 126832 bytes.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct LmuScoringData
{
    public LmuScoringInfo ScoringInfo;      // @0
    public ulong ScoringStreamSize;         // @552  size_t (alinhado em 8)
    public LmuVehicleScoringArray Vehicles; // @560  104 × 584
    public fixed byte ScoringStream[65536]; // @61296
}

/// <summary>SharedMemoryTelemetryData: 196356 bytes.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct LmuTelemetryData
{
    public byte ActiveVehicles;         // @0
    public byte PlayerVehicleIdx;       // @1
    public byte PlayerHasVehicle;       // @2
    public LmuTelemInfoArray TelemInfo; // @4    104 × 1888
}

/// <summary>SharedMemoryLayout (= SharedMemoryObjectOut): 324824 bytes. Nunca instanciar na pilha: só por ponteiro.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct LmuSharedMemory
{
    public const int MaxVehicles = 104;
    public const string MapName = "LMU_Data";
    public const string HoldEventName = "LMU_Data_HoldEvent";
    public const string DataEventName = "LMU_Data_DataEvent";
    public const string LockMapName = "LMU_SharedMemoryLockData";
    public const string LockEventName = "LMU_SharedMemoryLockEvent";

    public LmuGeneric Generic;          // @0
    public LmuPaths Paths;              // @332
    public LmuScoringData Scoring;      // @1632
    public LmuTelemetryData Telemetry;  // @128464
}

/// <summary>Trava compartilhada (LockData): dois LONG.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct LmuLockData
{
    public int Waiters;
    public int Busy;
}
