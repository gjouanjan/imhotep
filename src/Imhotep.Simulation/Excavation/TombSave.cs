using System.Security.Cryptography;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Save;
using Imhotep.Simulation.Supply;

namespace Imhotep.Simulation.Excavation;

/// <summary>Sauvegarde d'un chantier de tombe, dans la même enveloppe vérifiée que <see cref="SaveSystem"/>.</summary>
public static class TombSave
{
    public const int CurrentVersion = 5;
    private static readonly byte[] Magic = "IMHV"u8.ToArray();

    public static void SaveToFile(TombSimulation sim, string path) => SaveSystem.WriteAtomic(Serialize(sim), path);
    public static TombSimulation LoadFromFile(string path) => Deserialize(File.ReadAllBytes(path));
    public static byte[] Serialize(TombSimulation sim) => SaveSystem.Pack(Magic, CurrentVersion, w => Write(sim, w));
    public static TombSimulation Deserialize(byte[] bytes) => SaveSystem.Unpack(Magic, CurrentVersion, bytes, Read);

    public static string StateHash(TombSimulation sim)
    {
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms)) Write(sim, w);
        return Convert.ToHexString(SHA256.HashData(ms.ToArray()));
    }

    /// <summary>Les premières sauvegardes faisaient marcher les ouvriers à 8 km/h : ils reprennent un pas normal.</summary>
    private static float Pace(float saved) =>
        saved < 1.6f ? saved : TombSimulation.WalkMin + (saved - 2f) / 0.6f * TombSimulation.WalkSpread;

    private static void Write(TombSimulation s, BinaryWriter w)
    {
        w.Write(s.Config.Seed); w.Write(s.Workers.Count); w.Write(s.Config.TickRate); w.Write(s.Config.Tomb.ToJson());
        w.Write(s.Tick); w.Write(s.Rng.State); w.Write(s.Speed); w.Write(s.AutoAssign);
        w.Write(s.Oil); w.Write(s.Plaster); w.Write(s.Pigments); w.Write(s.DeliveryTimer); w.Write(s.DumpedBaskets);
        w.Write(s.ProcessionActive); w.Write(s.IsComplete); w.Write(s.ProcessionPos);
        w.Write(s.ProcessionPath.Count);
        foreach (int c in s.ProcessionPath) w.Write(c);
        w.Write(s.Stage.Length);
        for (int k = 0; k < s.Stage.Length; k++) { w.Write((byte)s.Stage[k]); w.Write(s.Rubble[k]); w.Write(s.RubbleClaimed[k]); w.Write(s.ReservedBy[k]); }
        for (int r = 0; r < 10; r++) w.Write(s.OpenTasks((Role)r));
        var a = s.Workers;
        for (int i = 0; i < a.Count; i++)
        {
            w.Write(a.X[i]); w.Write(a.Y[i]); w.Write(a.Z[i]); w.Write(a.Speed[i]); w.Write(a.Facing[i]);
            w.Write((byte)a.Role[i]); w.Write((byte)a.State[i]); w.Write(a.Timer[i]); w.Write(a.Carry[i]); w.Write(a.Task[i]);
            w.Write(a.PendingRole[i]); w.Write(s.Supplies[i]);
            int left = a.Path[i].Count - a.PathPos[i];
            w.Write(left);
            for (int p = a.PathPos[i]; p < a.Path[i].Count; p++) w.Write(a.Path[i][p]);
        }
        // Version 3 : incidents de la roche, blessés, salles laissées en dessin ; version 4 : contremaître ; version 5 : savoirs, jours de repos.
        s.WriteDecisions(w);
        // Version 2 : vivres et calendrier.
        w.Write(s.Supply != null);
        if (s.Supply == null) return;
        w.Write(s.OnStrike); w.Write(s.Supply.ShortageYear);
        s.Supply.Write(w);
    }

    private static TombSimulation Read(BinaryReader r, int version)
    {
        uint seed = r.ReadUInt32();
        int workers = r.ReadInt32(), rate = r.ReadInt32();
        TombDefinition tomb;
        try { tomb = TombDefinition.FromJson(r.ReadString()); }
        catch (MonumentDefinitionException e) { throw new SaveCorruptedException(e.Message); }
        long tick = r.ReadInt64();
        var s = new TombSimulation(new TombConfig { Tomb = tomb, Seed = seed, Workers = workers, TickRate = rate }, new Rng(1) { State = r.ReadUInt32() }, tick)
        {
            Speed = r.ReadInt32(), AutoAssign = r.ReadBoolean(),
            Oil = r.ReadSingle(), Plaster = r.ReadSingle(), Pigments = r.ReadSingle(), DeliveryTimer = r.ReadSingle(), DumpedBaskets = r.ReadInt32(),
            ProcessionActive = r.ReadBoolean(), IsComplete = r.ReadBoolean(), ProcessionPos = r.ReadSingle(),
        };
        int n = r.ReadInt32();
        for (int i = 0; i < n; i++) s.ProcessionPath.Add(r.ReadInt32());
        if (r.ReadInt32() != s.Stage.Length) throw new SaveCorruptedException("Nombre de cases incohérent avec le plan de la tombe.");
        for (int k = 0; k < s.Stage.Length; k++) { s.Stage[k] = (CellStage)r.ReadByte(); s.Rubble[k] = r.ReadByte(); s.RubbleClaimed[k] = r.ReadByte(); s.ReservedBy[k] = r.ReadInt32(); }
        for (int t = 0; t < 10; t++) s.SetOpenTasks((Role)t, r.ReadInt32());
        s.RebuildRooms();
        var a = s.Workers;
        for (int i = 0; i < a.Count; i++)
        {
            a.X[i] = a.PrevX[i] = r.ReadSingle(); a.Y[i] = a.PrevY[i] = r.ReadSingle(); a.Z[i] = a.PrevZ[i] = r.ReadSingle();
            a.Speed[i] = Pace(r.ReadSingle()); a.Facing[i] = r.ReadSByte();
            a.Role[i] = (Role)r.ReadByte(); a.State[i] = (WorkerState)r.ReadByte(); a.Timer[i] = r.ReadSingle(); a.Carry[i] = r.ReadInt32(); a.Task[i] = r.ReadInt32();
            a.PendingRole[i] = r.ReadByte(); s.Supplies[i] = r.ReadByte();
            int left = r.ReadInt32();
            for (int p = 0; p < left; p++) a.Path[i].Add(r.ReadInt32());
        }
        if (version >= 3) s.ReadDecisions(r, version);
        if (version >= 2 && r.ReadBoolean())
        {
            s.OnStrike = r.ReadBoolean();
            int shortage = r.ReadInt32();
            s.Supply = SupplyState.Read(r, Diet.Village, shortage);
        }
        return s;
    }
}
