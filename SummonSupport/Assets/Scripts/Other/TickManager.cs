using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runs the game's repeating timed work (regeneration, creature brains, attack loops, status effect timers) from one
/// Update, instead of one coroutine per creature per loop. A tick is a method that returns how many seconds until it
/// wants to run again; returning a negative number stops it. Ticks use scaled time, like WaitForSeconds did.
/// Callers keep their tick delegate in a field, so scheduling allocates nothing and Cancel can find it again.
/// </summary>
public sealed class TickManager : MonoBehaviour
{
    private struct Entry
    {
        public Func<float> Tick;
        public float Next;
    }

    private static TickManager instance;
    private readonly List<Entry> entries = new();
    private bool hasCancelled;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    private static TickManager Instance
    {
        get
        {
            if (instance == null)
            {
                GameObject host = new("TickManager");
                DontDestroyOnLoad(host);
                instance = host.AddComponent<TickManager>();
            }
            return instance;
        }
    }

    /// <summary>
    /// Runs <paramref name="tick"/> after <paramref name="delay"/> seconds. If it is already scheduled it runs at
    /// whichever of the two times is earlier.
    /// </summary>
    public static void Schedule(Func<float> tick, float delay)
    {
        if (tick == null) return;
        List<Entry> list = Instance.entries;
        float due = Time.time + Mathf.Max(0f, delay);
        int index = IndexOf(list, tick);
        if (index >= 0)
        {
            Entry entry = list[index];
            if (due < entry.Next)
            {
                entry.Next = due;
                list[index] = entry;
            }
            return;
        }
        list.Add(new Entry { Tick = tick, Next = due });
    }

    /// <summary>Stops <paramref name="tick"/> from running again. Does nothing if it is not scheduled.</summary>
    public static void Cancel(Func<float> tick)
    {
        if (instance == null || tick == null) return; // never create the manager just to cancel (e.g. while quitting)
        List<Entry> list = instance.entries;
        int index = IndexOf(list, tick);
        if (index < 0) return;
        list[index] = default; // removed after the current pass, so the list never shifts under Update
        instance.hasCancelled = true;
    }

    public static bool IsScheduled(Func<float> tick)
    {
        return instance != null && tick != null && IndexOf(instance.entries, tick) >= 0;
    }

    private static int IndexOf(List<Entry> list, Func<float> tick)
    {
        for (int i = 0; i < list.Count; i++)
            if (ReferenceEquals(list[i].Tick, tick)) return i;
        return -1;
    }

    private void Update()
    {
        float now = Time.time;
        int count = entries.Count; // ticks scheduled during this pass wait for the next frame
        for (int i = 0; i < count; i++)
        {
            Entry entry = entries[i];
            if (entry.Tick == null || entry.Next > now) continue;

            float next;
            try
            {
                next = entry.Tick();
            }
            catch (Exception exception)
            {
                // Like a coroutine that throws, a failing tick stops; the others keep running.
                Debug.LogException(exception, entry.Tick.Target as UnityEngine.Object);
                next = -1f;
            }

            // The tick may have cancelled or rescheduled itself while it ran.
            if (!ReferenceEquals(entries[i].Tick, entry.Tick)) continue;
            if (next < 0f)
            {
                entries[i] = default;
                hasCancelled = true;
            }
            else
            {
                entry.Next = now + next;
                entries[i] = entry;
            }
        }

        if (hasCancelled)
        {
            entries.RemoveAll(e => e.Tick == null);
            hasCancelled = false;
        }
    }
}
