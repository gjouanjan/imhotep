using System.IO.Compression;
using System.Security.Cryptography;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.World;

namespace Imhotep.Simulation.Save;

public sealed class SaveCorruptedException : Exception
{
    public SaveCorruptedException(string message) : base(message) { }
}

/// <summary>
/// Sauvegarde binaire versionnée (§19).
///
/// Fichier = en-tête clair  [ "IMHT" | version (int32) | longueur charge utile (int32) | SHA-256 (32 octets) ]
///         + charge utile compressée (GZip) de l'état complet.
///
/// - Versioning : chaque format a un numéro ; une migration par version permet de relire les anciennes parties.
/// - Intégrité : le SHA-256 détecte toute corruption avant de toucher à la partie en cours.
/// - Écriture atomique : fichier temporaire puis renommage, une coupure ne détruit jamais la sauvegarde précédente.
/// - Rotation : les sauvegardes automatiques tournent sur 3 emplacements.
///
/// Le prototype écrit le binaire à la main pour rester sans dépendance ; le jeu complet passera à
/// MessagePack-CSharp (MIT) quand le modèle de données grossira.
/// </summary>
public static class SaveSystem
{
    public const int CurrentVersion = 1;
    private static readonly byte[] Magic = "IMHT"u8.ToArray();

    // ------------------------------------------------------------------ API fichier

    public static void SaveToFile(Simulation sim, string path) => WriteAtomic(Serialize(sim), path);

    /// <summary>
    /// Écrit des octets déjà sérialisés. Permet de sérialiser entre deux ticks (rapide)
    /// puis d'écrire le fichier sur un thread secondaire sans figer le jeu.
    /// </summary>
    public static void WriteAtomic(byte[] bytes, string path)
    {
        string tmp = path + ".tmp";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            fs.Write(bytes);
            fs.Flush(true);
        }
        File.Move(tmp, path, overwrite: true);
    }

    public static Simulation LoadFromFile(string path) => Deserialize(File.ReadAllBytes(path));

    /// <summary>Sauvegarde automatique tournante : autosave_0, _1, _2.</summary>
    public static string AutoSave(Simulation sim, string directory, ref int slot)
    {
        string path = Path.Combine(directory, $"autosave_{slot}.imhsave");
        SaveToFile(sim, path);
        slot = (slot + 1) % 3;
        return path;
    }

    // ------------------------------------------------------------------ sérialisation

    public static byte[] Serialize(Simulation sim)
    {
        // L'état est d'abord écrit en mémoire, puis compressé d'un bloc : écrire champ par champ
        // directement dans GZipStream multiplie les petits appels et s'est révélé lent en build exportée.
        byte[] payload;
        using (var state = new MemoryStream(256 * 1024))
        {
            using (var w = new BinaryWriter(state, System.Text.Encoding.UTF8, leaveOpen: true))
                WriteState(sim, w);
            using var raw = new MemoryStream();
            using (var gz = new GZipStream(raw, CompressionLevel.Fastest, leaveOpen: true))
                gz.Write(state.GetBuffer(), 0, (int)state.Length);
            payload = raw.ToArray();
        }
        byte[] hash = SHA256.HashData(payload);
        using var file = new MemoryStream(payload.Length + 44);
        using (var w = new BinaryWriter(file))
        {
            w.Write(Magic);
            w.Write(CurrentVersion);
            w.Write(payload.Length);
            w.Write(hash);
            w.Write(payload);
        }
        return file.ToArray();
    }

    public static Simulation Deserialize(byte[] bytes)
    {
        if (bytes.Length < 44) throw new SaveCorruptedException("Fichier trop court.");
        if (!bytes.AsSpan(0, 4).SequenceEqual(Magic)) throw new SaveCorruptedException("Ce n'est pas une sauvegarde Imhotep.");
        int version = BitConverter.ToInt32(bytes, 4);
        int length = BitConverter.ToInt32(bytes, 8);
        if (version > CurrentVersion) throw new SaveCorruptedException($"Sauvegarde d'une version plus récente du jeu ({version}).");
        if (length != bytes.Length - 44) throw new SaveCorruptedException("Longueur incohérente : fichier tronqué.");
        var payload = bytes.AsSpan(44, length);
        if (!SHA256.HashData(payload).AsSpan().SequenceEqual(bytes.AsSpan(12, 32)))
            throw new SaveCorruptedException("Somme de contrôle invalide : fichier corrompu.");

        // Décompression d'un bloc en mémoire, puis lecture des champs depuis la mémoire
        // (lire champ par champ dans GZipStream coûtait 3,6 s en build release contre 25 ms en debug).
        var state = new MemoryStream(256 * 1024);
        using (var gz = new GZipStream(new MemoryStream(payload.ToArray()), CompressionMode.Decompress))
            gz.CopyTo(state);
        state.Position = 0;
        using var r = new BinaryReader(state);
        return ReadState(r, version);
    }

    /// <summary>Empreinte de l'état complet : sert aux tests de déterminisme.</summary>
    public static string StateHash(Simulation sim)
    {
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms)) WriteState(sim, w);
        return Convert.ToHexString(SHA256.HashData(ms.ToArray()));
    }

    private static void WriteState(Simulation sim, BinaryWriter w)
    {
        var c = sim.Config;
        w.Write(c.Seed); w.Write(c.MapWidth); w.Write(c.MapHeight); w.Write(c.Workers);
        w.Write(c.DiggerRatio); w.Write(c.Blocks); w.Write(c.PlacedFraction); w.Write(c.TickRate);
        w.Write(sim.Tick);
        w.Write(sim.Rng.State);
        w.Write(sim.Speed);
        w.Write(sim.DigPlanNext);

        var g = sim.Grid;
        w.Write(g.Cells.Length);
        foreach (var t in g.Cells) w.Write((byte)t);

        var b = sim.Blocks;
        w.Write(b.Count);
        w.Write(b.NextToAssign);
        for (int i = 0; i < b.Count; i++)
        {
            w.Write(b.BX[i]); w.Write(b.BY[i]); w.Write(b.Layer[i]);
            w.Write((byte)b.State[i]); w.Write((byte)b.Stone[i]); w.Write(b.Quality[i]); w.Write(b.WeightTons[i]);
        }

        var k = sim.Workers;
        w.Write(k.Count);
        for (int i = 0; i < k.Count; i++)
        {
            w.Write(k.X[i]); w.Write(k.Y[i]); w.Write(k.Level[i]);
            w.Write((byte)k.Kind[i]); w.Write((byte)k.State[i]); w.Write(k.Timer[i]);
            w.Write(k.Carry[i]); w.Write(k.StepTarget[i]); w.Write(k.DigTask[i]);
            w.Write(k.Speed[i]); w.Write(k.Facing[i]);
        }
    }

    private static Simulation ReadState(BinaryReader r, int version)
    {
        // Point d'entrée des migrations : if (version == 1) { ... lire l'ancien format et convertir ... }
        var config = new SimConfig
        {
            Seed = r.ReadUInt32(), MapWidth = r.ReadInt32(), MapHeight = r.ReadInt32(), Workers = r.ReadInt32(),
            DiggerRatio = r.ReadSingle(), Blocks = r.ReadInt32(), PlacedFraction = r.ReadSingle(), TickRate = r.ReadInt32(),
        };
        long tick = r.ReadInt64();
        var rng = new Rng(1) { State = r.ReadUInt32() };
        int speed = r.ReadInt32();
        int digPlanNext = r.ReadInt32();

        var grid = new Grid(config.MapWidth, config.MapHeight, 2);
        int cells = r.ReadInt32();
        if (cells != grid.Cells.Length) throw new SaveCorruptedException("Taille de carte incohérente.");
        for (int i = 0; i < cells; i++) grid.Cells[i] = (Terrain)r.ReadByte();

        int blockCount = r.ReadInt32();
        var blocks = new BlockStore(blockCount) { NextToAssign = r.ReadInt32() };
        for (int i = 0; i < blockCount; i++)
        {
            blocks.BX[i] = r.ReadInt16(); blocks.BY[i] = r.ReadInt16(); blocks.Layer[i] = r.ReadInt16();
            blocks.State[i] = (BlockState)r.ReadByte(); blocks.Stone[i] = (StoneType)r.ReadByte();
            blocks.Quality[i] = r.ReadByte(); blocks.WeightTons[i] = r.ReadSingle();
        }
        blocks.BuildIndex();

        int workerCount = r.ReadInt32();
        var workers = new WorkerStore(workerCount);
        for (int i = 0; i < workerCount; i++)
        {
            workers.X[i] = workers.PrevX[i] = r.ReadSingle();
            workers.Y[i] = workers.PrevY[i] = r.ReadSingle();
            workers.Level[i] = workers.PrevLevel[i] = r.ReadByte();
            workers.Kind[i] = (WorkerKind)r.ReadByte(); workers.State[i] = (WorkerState)r.ReadByte();
            workers.Timer[i] = r.ReadSingle();
            workers.Carry[i] = r.ReadInt32(); workers.StepTarget[i] = r.ReadInt32(); workers.DigTask[i] = r.ReadInt32();
            workers.Speed[i] = r.ReadSingle(); workers.Facing[i] = r.ReadSByte();
        }

        return new Simulation(config, grid, blocks, workers, rng, tick, digPlanNext) { Speed = speed };
    }
}
