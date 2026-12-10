namespace RiftRivet
{
    public sealed class Wormhole
    {
        public readonly string name, theme, material, boss;
        public readonly float health, damage, movement, eliteChance, channel, prizeChance;
        public readonly int count, density, rating;
        Wormhole(string name, string theme, string material, string boss, float health, float damage,
            float movement, int count, float eliteChance, int density, float channel, float prizeChance, int rating)
        {
            this.name = name; this.theme = theme; this.material = material; this.boss = boss;
            this.health = health; this.damage = damage; this.movement = movement; this.count = count;
            this.eliteChance = eliteChance; this.density = density; this.channel = channel;
            this.prizeChance = prizeChance; this.rating = rating;
        }
        public static readonly Wormhole[] All = {
            new Wormhole("I 初始虫洞","废弃航道","废铁","航道守门者",1,1,1,3,0,1,3,.65f,100),
            new Wormhole("II 迷失虫洞","残骸星域","稀有合金","残骸收割者",1.5f,1.25f,1.08f,4,.12f,2,3.4f,.28f,180),
            new Wormhole("III 风暴虫洞","能量风暴","科技核心","风暴放射体",2.2f,1.6f,1.15f,5,.25f,3,3.8f,.42f,260),
            new Wormhole("IV 深渊虫洞","空间裂解区","高级研究材料","裂解双星",3.2f,2.2f,1.25f,6,.38f,4,4.2f,.35f,360),
            new Wormhole("V 虚空虫洞","未知边界","虚空晶体","边界吞噬者",4.8f,3,1.35f,7,.52f,5,4.6f,.22f,480)
        };
        public string Preview => $"{theme} · 推荐战力 {rating}\n目标：击破{boss}，在信标撤离\n敌群 {count} · 精英 {eliteChance:P0}\n资源 {material} · Boss 装备率 {prizeChance:P0}\n撤离读条 {channel:0.#} 秒";
    }
}
