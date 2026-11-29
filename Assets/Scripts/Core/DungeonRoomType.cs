namespace DreamDungeon
{
    public enum DungeonRoomType
    {
        Entrance = 0,
        DungeonCore = 1,
        MonsterRoom = 2,
        TreasureRoom = 3,
        MagicRoom = 5,
        BossRoom = 6,
        Path = 7
    }

    public enum DungeonCellType
    {
        Empty = 0,
        Entrance = 1,
        DungeonCore = 2,
        MonsterRoom = 3,
        TreasureRoom = 4,
        MagicRoom = 6,
        BossRoom = 7,
        Path = 8
    }

    public enum DungeonBuildTool
    {
        Room,
        Path,
        Move,
        Remove
    }
}
