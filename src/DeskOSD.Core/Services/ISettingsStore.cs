using DeskOSD.Core.Models;

namespace DeskOSD.Core.Services;

public interface ISettingsStore
{
    AppSettings Load();
    void Save(AppSettings settings);
}
