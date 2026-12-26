namespace Ktx.Home;

public sealed record HomeStats(int SinhVienDangO, int PhongConCho);

public interface IHomeDal
{
    Task<HomeStats> ReadStatsAsync();
}

public sealed class HomeBus(IHomeDal dal)
{
    public Task<HomeStats> GetStatsAsync() => dal.ReadStatsAsync();
}
