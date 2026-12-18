using SmartX.Api.Models;

namespace SmartX.Api.Repositories;


public interface ISensorRepository
{
    void Add(SensorProfile profile);
    SensorProfile? GetById(string deviceId);
    IEnumerable<SensorProfile> GetAll();
    bool Remove(string deviceId);
}
