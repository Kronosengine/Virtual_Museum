using System;
using System.Collections.Generic;
using UnityEngine;

// Многоуровневая навигация и математическая защита графа переходов:
// 1) Стек маршрута без циклов (Cycle-Trimming Stack):
//    Если маршрут [Холл, A, B] и посетитель переходит из B в A — стек обрезается до [Холл, A],
//    а не разрастается в [Холл, A, B, A]. Возврат из A ведёт прямо в Холл.
// 2) Двухстороннее правило гарантированного выхода (без «магических имён» дверей!):
//    - Нельзя назначить телепорт E в комнату X (кроме стартовой), если в X нет ни одного объекта с E -> "back".
//    - Нельзя сохранить комнату X (Ctrl+S), если на неё ведут телепорты из других комнат, а последний выход удалён/выключен.
// 3) Быстрый BFS-обход графа комнат в редакторе с предупреждением о кольцевых маршрутах (A <-> B).
public static class RoomNavigation
{
    private static readonly List<string> routeStack = new List<string>();

    public static IReadOnlyList<string> RouteStack => routeStack;

    // Глубина вложенности от стартового зала (0 = старт, 1 = 1 переход, 2+ = 2 и более комнат вглубь)
    public static int Depth => Mathf.Max(0, routeStack.Count - 1);

    // Прямой возврат к любой ранее посещённой комнате в последовательности маршрута (обрезает хвост)
    public static string JumpToIndex(int index)
    {
        if (index < 0 || index >= routeStack.Count) return null;
        string target = routeStack[index];
        int removeStart = index + 1;
        if (removeStart < routeStack.Count)
            routeStack.RemoveRange(removeStart, routeStack.Count - removeStart);
        return target;
    }

    public static void ResetToRoom(string roomId)
    {
        routeStack.Clear();
        if (!string.IsNullOrWhiteSpace(roomId))
            routeStack.Add(roomId);
    }

    // Переход вперёд по телепорту (E -> room) с автоматическим обрезанием циклов
    public static void RecordTeleportForward(string fromRoomId, string targetRoomId)
    {
        if (string.IsNullOrWhiteSpace(targetRoomId)) return;

        if (routeStack.Count == 0 && !string.IsNullOrWhiteSpace(fromRoomId))
            routeStack.Add(fromRoomId);

        int existingIdx = IndexOfRoom(targetRoomId);
        if (existingIdx >= 0)
        {
            // Целевая комната уже в пройденном маршруте -> обрезаем хвост (защита от циклов!)
            int removeStart = existingIdx + 1;
            if (removeStart < routeStack.Count)
                routeStack.RemoveRange(removeStart, routeStack.Count - removeStart);
        }
        else
        {
            routeStack.Add(targetRoomId);
        }
    }

    // Выход на шаг назад по маршруту (E -> back); если стек пуст — ведёт в стартовую комнату (fallback)
    public static string PopBackTarget(string currentRoomId)
    {
        string fallback = string.IsNullOrEmpty(ContentStore.StartRoomId) ? "hall" : ContentStore.StartRoomId;

        if (routeStack.Count > 0)
        {
            int curIdx = IndexOfRoom(currentRoomId);
            if (curIdx > 0)
            {
                string prev = routeStack[curIdx - 1];
                routeStack.RemoveRange(curIdx, routeStack.Count - curIdx);
                return prev;
            }
            if (routeStack.Count >= 2)
            {
                routeStack.RemoveAt(routeStack.Count - 1);
                return routeStack[routeStack.Count - 1];
            }
        }

        if (!string.Equals(currentRoomId, fallback, StringComparison.OrdinalIgnoreCase))
        {
            ResetToRoom(fallback);
            return fallback;
        }
        return null;
    }

    public static string PeekBackTarget(string currentRoomId)
    {
        string fallback = string.IsNullOrEmpty(ContentStore.StartRoomId) ? "hall" : ContentStore.StartRoomId;
        int curIdx = IndexOfRoom(currentRoomId);
        if (curIdx > 0) return routeStack[curIdx - 1];
        if (routeStack.Count >= 2) return routeStack[routeStack.Count - 2];
        return string.Equals(currentRoomId, fallback, StringComparison.OrdinalIgnoreCase) ? null : fallback;
    }

    static int IndexOfRoom(string roomId)
    {
        if (string.IsNullOrWhiteSpace(roomId)) return -1;
        for (int i = 0; i < routeStack.Count; i++)
            if (string.Equals(routeStack[i], roomId, StringComparison.OrdinalIgnoreCase))
                return i;
        return -1;
    }

    // ---------- проверка двухсторонней целостности выходов и графа комнат ----------

    public static RoomData ReadRoomData(string roomId)
    {
        return ContentStore.ReadRoomDataCached(roomId);
    }

    public static bool HasExitBack(RoomData data)
    {
        if (data == null || data.objects == null) return false;
        foreach (ObjectData o in data.objects)
        {
            if (o != null && o.IsExitBackPortal())
                return true;
        }
        return false;
    }

    public static bool RoomHasExitBack(string roomId, RoomData overrideRoom = null)
    {
        if (overrideRoom != null && string.Equals(overrideRoom.id, roomId, StringComparison.OrdinalIgnoreCase))
            return HasExitBack(overrideRoom);
        return HasExitBack(ReadRoomData(roomId));
    }

    public static bool IsStartRoom(string roomId)
    {
        string startId = string.IsNullOrEmpty(ContentStore.StartRoomId) ? "hall" : ContentStore.StartRoomId;
        return string.Equals(roomId, startId, StringComparison.OrdinalIgnoreCase);
    }

    // Проверка №1: можно ли в редакторе назначить телепорт из fromRoomId в targetRoomId?
    public static bool CanLinkTeleportTo(string fromRoomId, string targetRoomId, RoomData currentRoomOverride, out string error, out string warning)
    {
        error = null;
        warning = null;

        if (string.IsNullOrWhiteSpace(targetRoomId))
        {
            error = "Не выбрана целевая комната.";
            return false;
        }

        if (string.Equals(fromRoomId, targetRoomId, StringComparison.OrdinalIgnoreCase))
        {
            error = "Нельзя назначить телепорт в ту же самую комнату.";
            return false;
        }

        if (!IsStartRoom(targetRoomId) && !RoomHasExitBack(targetRoomId, currentRoomOverride))
        {
            error = "В комнате нет выхода (E → Вернуться назад) — сначала добавьте выход внутри неё.";
            return false;
        }

        // Быстрый BFS: проверяем, ведёт ли путь из targetRoomId обратно в fromRoomId (создание кольца)
        if (IsReachableViaForwardLinks(targetRoomId, fromRoomId, currentRoomOverride))
        {
            warning = "Создаётся кольцевой маршрут (A ↔ B). При переходе стек автоматически обрежет повтор без зацикливания.";
        }

        return true;
    }

    // Ищет все комнаты, из которых ведут телепорты (E -> room) в roomId
    public static List<RoomInfo> FindIncomingLinkRooms(string roomId, RoomData roomDataForAliases = null)
    {
        List<RoomInfo> incoming = new List<RoomInfo>();
        if (string.IsNullOrWhiteSpace(roomId)) return incoming;

        string targetTitle = roomDataForAliases != null ? roomDataForAliases.title : null;
        string targetModel = roomDataForAliases != null ? roomDataForAliases.roomModel : null;

        foreach (RoomInfo info in ContentStore.ListRooms())
        {
            if (info == null || string.Equals(info.id, roomId, StringComparison.OrdinalIgnoreCase)) continue;
            RoomData d = ReadRoomData(info.id);
            if (d == null || d.objects == null) continue;

            foreach (ObjectData o in d.objects)
            {
                if (o == null || !o.IsRoomTeleportPortal()) continue;
                bool matches = string.Equals(o.target, roomId, StringComparison.OrdinalIgnoreCase)
                    || Session.MatchesRoomAlias(o.target, roomId, targetTitle, targetModel);
                if (matches)
                {
                    incoming.Add(info);
                    break;
                }
            }
        }
        return incoming;
    }

    // Проверка №2: можно ли сохранить комнату (Ctrl+S), если из неё убрали последний выход?
    public static bool CanSaveRoom(RoomData currentRoom, out string blockError)
    {
        blockError = null;
        if (currentRoom == null || string.IsNullOrWhiteSpace(currentRoom.id)) return true;
        if (IsStartRoom(currentRoom.id)) return true;
        if (HasExitBack(currentRoom)) return true;

        List<RoomInfo> refs = FindIncomingLinkRooms(currentRoom.id, currentRoom);
        if (refs.Count == 0) return true;

        List<string> names = new List<string>();
        foreach (RoomInfo r in refs)
            names.Add(string.IsNullOrEmpty(r.title) ? r.id : r.title);

        blockError = "Нельзя сохранить комнату без выхода (E → Вернуться назад), пока на неё ведут телепорты из: "
            + string.Join(", ", names) + ".";
        return false;
    }

    static bool IsReachableViaForwardLinks(string startId, string goalId, RoomData overrideRoom)
    {
        if (string.IsNullOrWhiteSpace(startId) || string.IsNullOrWhiteSpace(goalId)) return false;

        List<RoomInfo> allRooms = ContentStore.ListRooms();
        Dictionary<string, RoomData> map = new Dictionary<string, RoomData>(StringComparer.OrdinalIgnoreCase);
        foreach (RoomInfo r in allRooms)
        {
            if (r == null || string.IsNullOrEmpty(r.id)) continue;
            RoomData d = (overrideRoom != null && string.Equals(overrideRoom.id, r.id, StringComparison.OrdinalIgnoreCase))
                ? overrideRoom
                : ReadRoomData(r.id);
            if (d != null) map[r.id] = d;
        }

        Queue<string> q = new Queue<string>();
        HashSet<string> visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        q.Enqueue(startId);
        visited.Add(startId);

        while (q.Count > 0)
        {
            string cur = q.Dequeue();
            if (!map.TryGetValue(cur, out RoomData d) || d == null || d.objects == null) continue;
            foreach (ObjectData o in d.objects)
            {
                if (o == null || !o.IsRoomTeleportPortal()) continue;
                string next = ResolveRoomIdInMap(o.target, map);
                if (string.IsNullOrEmpty(next)) continue;
                if (string.Equals(next, goalId, StringComparison.OrdinalIgnoreCase)) return true;
                if (visited.Add(next)) q.Enqueue(next);
            }
        }
        return false;
    }

    static string ResolveRoomIdInMap(string rawTarget, Dictionary<string, RoomData> map)
    {
        if (string.IsNullOrWhiteSpace(rawTarget)) return null;
        if (map.ContainsKey(rawTarget)) return rawTarget;
        foreach (var kv in map)
        {
            RoomData d = kv.Value;
            if (Session.MatchesRoomAlias(rawTarget, kv.Key, d != null ? d.title : null, d != null ? d.roomModel : null))
                return kv.Key;
        }
        return null;
    }
}
