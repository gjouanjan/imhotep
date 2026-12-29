using System.IO.Compression;
using System.Security.Cryptography;
using Imhotep.Simulation.Agents;
using Imhotep.Simulation.Construction;
using Imhotep.Simulation.Core;
using Imhotep.Simulation.Monuments;
using Imhotep.Simulation.Skills;
using Imhotep.Simulation.Supply;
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
    public const int CurrentVersion = 17;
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

    public static byte[] Serialize(Simulation sim) => Pack(Magic, CurrentVersion, w => WriteState(sim, w));

    public static Simulation Deserialize(byte[] bytes) => Unpack(Magic, CurrentVersion, bytes, ReadState);

    /// <summary>Enveloppe commune à toutes les sauvegardes : signature, version, longueur, SHA-256, charge utile compressée.</summary>
    internal static byte[] Pack(byte[] magic, int version, Action<BinaryWriter> write)
    {
        // L'état est d'abord écrit en mémoire, puis compressé d'un bloc : écrire champ par champ
        // directement dans GZipStream multiplie les petits appels et s'est révélé lent en build exportée.
        byte[] payload;
        using (var state = new MemoryStream(256 * 1024))
        {
            using (var w = new BinaryWriter(state, System.Text.Encoding.UTF8, leaveOpen: true))
                write(w);
            using var raw = new MemoryStream();
            using (var gz = new GZipStream(raw, CompressionLevel.Fastest, leaveOpen: true))
                gz.Write(state.GetBuffer(), 0, (int)state.Length);
            payload = raw.ToArray();
        }
        byte[] hash = SHA256.HashData(payload);
        using var file = new MemoryStream(payload.Length + 44);
        using (var w = new BinaryWriter(file))
        {
            w.Write(magic);
            w.Write(version);
            w.Write(payload.Length);
            w.Write(hash);
            w.Write(payload);
        }
        return file.ToArray();
    }

    internal static T Unpack<T>(byte[] magic, int currentVersion, byte[] bytes, Func<BinaryReader, int, T> read)
    {
        if (bytes.Length < 44) throw new SaveCorruptedException("Fichier trop court.");
        if (!bytes.AsSpan(0, 4).SequenceEqual(magic)) throw new SaveCorruptedException("Ce n'est pas une sauvegarde Imhotep de ce type de chantier.");
        int version = BitConverter.ToInt32(bytes, 4);
        int length = BitConverter.ToInt32(bytes, 8);
        if (version > currentVersion) throw new SaveCorruptedException($"Sauvegarde d'une version plus récente du jeu ({version}).");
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
        return read(r, version);
    }

    /// <summary>Empreinte de l'état complet : sert aux tests de déterminisme.</summary>
    public static string StateHash(Simulation sim)
    {
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms)) WriteState(sim, w);
        return Convert.ToHexString(SHA256.HashData(ms.ToArray()));
    }

    private static void WriteLegs(BinaryWriter w, Movers m, int i)
    {
        w.Write(m.StepTarget[i]);
        w.Write((byte)m.LegPos[i]);
        w.Write((byte)m.Legs[i].Count);
        foreach (var leg in m.Legs[i]) { w.Write((byte)leg.Flow); w.Write(leg.X); w.Write(leg.Y); }
    }

    private static void ReadLegs(BinaryReader r, Movers m, int i)
    {
        m.StepTarget[i] = r.ReadInt32();
        int pos = r.ReadByte();
        int n = r.ReadByte();
        m.Legs[i].Clear();
        for (int k = 0; k < n; k++) m.Legs[i].Add(new Leg((Station)r.ReadByte(), r.ReadSingle(), r.ReadSingle()));
        m.LegPos[i] = pos;
    }

    private static void WriteState(Simulation sim, BinaryWriter w)
    {
        var c = sim.Config;
        w.Write(c.Seed); w.Write(c.MapWidth); w.Write(c.MapHeight); w.Write(c.Workers);
        w.Write(c.DiggerShare); w.Write(c.QuarrymanShare); w.Write(c.HaulerShare); w.Write(c.MasonShare); w.Write(c.RampBuilderShare);
        w.Write(c.Sledges); w.Write(c.StartRubble); w.Write(c.PrebuiltFraction); w.Write(c.TickRate);
        w.Write(c.Monument.ToJson());

        w.Write(sim.Tick);
        w.Write(sim.Rng.State);
        w.Write(sim.Speed);
        w.Write(sim.DigPlanNext);
        var (cq, cb, dis) = sim.Cursors;
        w.Write(cq); w.Write(cb); w.Write(dis);

        var g = sim.Grid;
        w.Write(g.Cells.Length);
        foreach (var t in g.Cells) w.Write((byte)t);

        var b = sim.Blocks;
        w.Write(b.Count);
        for (int i = 0; i < b.Count; i++)
        {
            w.Write((byte)b.State[i]); w.Write((byte)b.Where[i]); w.Write(b.Slot[i]); w.Write(b.Holder[i]);
            w.Write(b.Progress[i]); w.Write(b.Quality[i]); w.Write(b.WeightTons[i]);
            if (b.State[i] == BlockState.Positioning) { w.Write(b.MX[i]); w.Write(b.MY[i]); } // version 4 : bloc poussé sur l'assise
        }

        var site = sim.Site;
        w.Write(site.RampColumns);
        if (sim.Plan.Stages.Count > 1) w.Write(site.RampStage); // les parties d'un seul projet gardent leur format
        for (int k = 0; k < site.RampColumns; k++) { w.Write(site.RampTop[k]); w.Write(site.RampProgress[k]); }
        foreach (short l in site.WrapLoad) w.Write(l); // vide sans rampe enveloppante : le format des autres parties ne change pas
        foreach (var arr in new[] { site.QuarrySlotBlock, site.YardSlotBlock, site.QuaySlotBlock })
        {
            w.Write(arr.Length);
            foreach (int v in arr) w.Write(v);
        }
        w.Write(site.Rubble);
        w.Write((byte)site.Boat); w.Write(site.BoatX); w.Write(site.BoatY); w.Write(site.BoatTimer);
        w.Write(site.BoatCargo.Count);
        foreach (int v in site.BoatCargo) w.Write(v);

        var k2 = sim.Workers;
        w.Write(k2.Count);
        for (int i = 0; i < k2.Count; i++)
        {
            w.Write(k2.X[i]); w.Write(k2.Y[i]); w.Write(k2.Z[i]); w.Write(k2.Level[i]);
            w.Write((byte)k2.Role[i]); w.Write((byte)k2.State[i]); w.Write(k2.Timer[i]);
            w.Write(k2.Carry[i]); w.Write(k2.Task[i]); w.Write(k2.PendingRole[i]);
            w.Write(k2.Speed[i]); w.Write(k2.Facing[i]);
            WriteLegs(w, k2, i);
        }

        var s = sim.Sledges;
        w.Write(s.Count);
        for (int i = 0; i < s.Count; i++)
        {
            w.Write(s.X[i]); w.Write(s.Y[i]); w.Write(s.Z[i]); w.Write(s.Facing[i]); w.Write(s.DirX[i]); w.Write(s.DirY[i]);
            w.Write((byte)s.State[i]); w.Write((byte)s.Job[i]); w.Write(s.Block[i]); w.Write(s.DropSlot[i]); w.Write(s.Timer[i]);
            for (int k = 0; k < s.CrewSize; k++) w.Write(s.CrewOf(i, k));
            WriteLegs(w, s, i);
            // Version 4 : les haleurs mènent, le traîneau suit.
            w.Write(s.LeadX[i]); w.Write(s.LeadY[i]); w.Write(s.HeadX[i]); w.Write(s.HeadY[i]); w.Write(s.Waited[i]); w.Write(s.Forcing[i]); w.Write(s.Blocker[i]);
            w.Write(s.Size[i]); // version 5 : effectif selon le poids
        }

        sim.WriteDecisions(w); // version 7 (la 6 est celle du ravitaillement) ; équipes en version 8, malfaçons en version 9, crue en version 11, demandes du roi en version 14
        // Version 3 : connaissances et parures du souterrain.
        w.Write(sim.FinishNext);
        sim.WritePaths(w);
        w.Write(sim.Skills != null);
        if (sim.Skills is { } skills)
        {
            w.Write(skills.Catalogue.ToJson());
            foreach (float p in skills.Progress) w.Write(p);
            w.Write(skills.Trial); w.Write(skills.TrialLeft);
        }

        // Version 6 : vivres et calendrier.
        w.Write(sim.Supply != null);
        sim.Supply?.Write(w);
        sim.WriteTraffic(w); // version 10 : passages réservés et patience des attelages
        sim.WriteGroundwork(w); // version 12 : terrain, puits et caveau ; équipe du puits en version 17
        w.Write(sim.Foreman?.ToJson() ?? ""); // version 13
    }

    private static Simulation ReadState(BinaryReader r, int version)
    {
        // Point d'entrée des migrations. La version 1 (micro-prototype sans construction) n'est pas convertible.
        if (version < 2) throw new SaveCorruptedException("Sauvegarde du micro-prototype technique (version 1) : incompatible avec le système de construction.");
        var seed = r.ReadUInt32();
        int mapW = r.ReadInt32(), mapH = r.ReadInt32(), workers = r.ReadInt32();
        float dig = r.ReadSingle(), quarry = r.ReadSingle(), haul = r.ReadSingle(), mason = r.ReadSingle(), ramp = r.ReadSingle();
        int sledges = r.ReadInt32(), rubble = r.ReadInt32();
        float prebuilt = r.ReadSingle();
        int tickRate = r.ReadInt32();
        MonumentDefinition monument;
        try { monument = MonumentDefinition.FromJson(r.ReadString()); }
        catch (MonumentDefinitionException e) { throw new SaveCorruptedException(e.Message); }
        var config = new SimConfig
        {
            Seed = seed, MapWidth = mapW, MapHeight = mapH, Workers = workers,
            DiggerShare = dig, QuarrymanShare = quarry, HaulerShare = haul, MasonShare = mason, RampBuilderShare = ramp,
            Sledges = sledges, StartRubble = rubble, PrebuiltFraction = prebuilt, TickRate = tickRate, Monument = monument,
        };
        long tick = r.ReadInt64();
        var rng = new Rng(1) { State = r.ReadUInt32() };
        var sim = new Simulation(config, rng, tick) { Speed = r.ReadInt32() };
        sim.DigPlanNext = r.ReadInt32();
        sim.SetCursors(r.ReadInt32(), r.ReadInt32(), r.ReadBoolean());

        var grid = sim.Grid;
        int cells = r.ReadInt32();
        if (cells != grid.Cells.Length) throw new SaveCorruptedException("Taille de carte incohérente.");
        for (int i = 0; i < cells; i++)
        {
            // La surface se déduit entièrement du plan du chantier (une ancienne partie profite ainsi de la piste) ;
            // seul le souterrain change en cours de jeu.
            var t = (Terrain)r.ReadByte();
            if (i >= grid.CellsPerLevel) grid.Cells[i] = t;
        }

        var b = sim.Blocks;
        if (r.ReadInt32() != b.Count) throw new SaveCorruptedException("Nombre de blocs incohérent avec le plan du monument.");
        for (int i = 0; i < b.Count; i++)
        {
            b.State[i] = (BlockState)r.ReadByte(); b.Where[i] = (BlockSite)r.ReadByte(); b.Slot[i] = r.ReadInt16(); b.Holder[i] = r.ReadInt32();
            b.Progress[i] = r.ReadSingle(); b.Quality[i] = r.ReadByte(); b.WeightTons[i] = r.ReadSingle();
            if (version < 4 || b.State[i] != BlockState.Positioning) continue;
            b.MX[i] = b.PrevMX[i] = r.ReadSingle(); b.MY[i] = b.PrevMY[i] = r.ReadSingle();
        }

        var site = sim.Site;
        if (r.ReadInt32() != site.RampColumns) throw new SaveCorruptedException("Rampe incohérente avec le plan du monument.");
        if (sim.Plan.Stages.Count > 1)
        {
            int stage = r.ReadInt32();
            if (stage < 0 || stage >= sim.Plan.Stages.Count) throw new SaveCorruptedException("Projet inconnu.");
            site.SetRampStage(stage);
        }
        for (int k = 0; k < site.RampColumns; k++) { site.RampTop[k] = r.ReadInt16(); site.RampProgress[k] = r.ReadByte(); }
        for (int k = 0; k < site.WrapLoad.Length; k++) site.WrapLoad[k] = r.ReadInt16();
        foreach (var arr in new[] { site.QuarrySlotBlock, site.YardSlotBlock, site.QuaySlotBlock })
        {
            if (r.ReadInt32() != arr.Length) throw new SaveCorruptedException("Emplacements incohérents.");
            for (int k = 0; k < arr.Length; k++) arr[k] = r.ReadInt32();
        }
        site.Rubble = r.ReadInt32();
        site.Boat = (BoatState)r.ReadByte();
        site.BoatX = site.PrevBoatX = r.ReadSingle();
        site.BoatY = site.PrevBoatY = r.ReadSingle();
        site.BoatTimer = r.ReadSingle();
        int cargo = r.ReadInt32();
        for (int k = 0; k < cargo; k++) site.BoatCargo.Add(r.ReadInt32());

        var wk = sim.Workers;
        if (r.ReadInt32() != wk.Count) throw new SaveCorruptedException("Nombre d'ouvriers incohérent.");
        for (int i = 0; i < wk.Count; i++)
        {
            wk.X[i] = wk.PrevX[i] = r.ReadSingle();
            wk.Y[i] = wk.PrevY[i] = r.ReadSingle();
            wk.Z[i] = wk.PrevZ[i] = r.ReadSingle();
            wk.Level[i] = wk.PrevLevel[i] = r.ReadByte();
            wk.Role[i] = (Role)r.ReadByte(); wk.State[i] = (WorkerState)r.ReadByte(); wk.Timer[i] = r.ReadSingle();
            wk.Carry[i] = r.ReadInt32(); wk.Task[i] = r.ReadInt32(); wk.PendingRole[i] = r.ReadByte();
            wk.Speed[i] = r.ReadSingle(); wk.Facing[i] = r.ReadSByte();
            ReadLegs(r, wk, i);
        }

        var s = sim.Sledges;
        if (r.ReadInt32() != s.Count) throw new SaveCorruptedException("Nombre de traîneaux incohérent.");
        for (int i = 0; i < s.Count; i++)
        {
            s.X[i] = s.PrevX[i] = r.ReadSingle();
            s.Y[i] = s.PrevY[i] = r.ReadSingle();
            s.Z[i] = s.PrevZ[i] = r.ReadSingle();
            s.Facing[i] = r.ReadSByte(); s.DirX[i] = r.ReadSingle(); s.DirY[i] = r.ReadSingle();
            s.State[i] = (SledgeState)r.ReadByte(); s.Job[i] = (SledgeJob)r.ReadByte(); s.Block[i] = r.ReadInt32();
            s.DropSlot[i] = r.ReadInt32(); s.Timer[i] = r.ReadSingle();
            for (int k = 0; k < s.CrewSize; k++) s.SetCrew(i, k, r.ReadInt32());
            ReadLegs(r, s, i);
            s.Speed[i] = 1.5f;
            s.Straighten(i, sim.RopeLength(i));
            if (version < 4) continue;
            s.LeadX[i] = r.ReadSingle(); s.LeadY[i] = r.ReadSingle(); s.HeadX[i] = r.ReadSingle(); s.HeadY[i] = r.ReadSingle();
            s.Waited[i] = r.ReadSingle(); s.Forcing[i] = r.ReadSingle(); s.Blocker[i] = r.ReadInt32();
            if (version >= 5) s.Size[i] = Math.Clamp(r.ReadInt32(), 1, s.CrewSize);
        }

        if (version >= 7) sim.ReadDecisions(r, version);
        if (version >= 3)
        {
            sim.FinishNext = r.ReadInt32();
            sim.ReadPaths(r);
            if (r.ReadBoolean())
            {
                try { sim.Skills = new SkillState(SkillCatalogue.FromJson(r.ReadString())); }
                catch (FormatException e) { throw new SaveCorruptedException(e.Message); }
                for (int k = 0; k < sim.Skills.Progress.Length; k++) sim.Skills.Progress[k] = r.ReadSingle();
                sim.Skills.Trial = r.ReadInt32(); sim.Skills.TrialLeft = r.ReadSingle();
                sim.Skills.RefreshBoosts();
            }
        }

        if (version >= 6 && r.ReadBoolean()) sim.Supply = SupplyState.Read(r);
        if (version >= 10) sim.ReadTraffic(r);
        if (version >= 12) sim.ReadGroundwork(r, version); // le monument d'une partie plus ancienne ne prévoit pas ces travaux
        if (version >= 13) sim.RestoreForeman(Campaign.Foreman.FromJson(r.ReadString()));

        sim.AfterLoad(pathsRestored: version >= 3, reroute: version < 4);
        return sim;
    }
}
