namespace DreamDungeon
{
    public enum DungeonRoomType
    {
        Entrance = 0,
        DungeonCore = 1,
        MonsterRoom = 2,
        TreasureRoom = 3,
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
