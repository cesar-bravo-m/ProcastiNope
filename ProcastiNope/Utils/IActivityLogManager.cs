using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace ProcastiNope.Utils;

public interface ILocalUserStorage
{
    string BaseDirectory { get; }

    string GetPath(string relativeFileName);

    Task SaveCsvAsync(string relativeFileName, IEnumerable<string[]> rows);

    Task<List<string[]>> LoadCsvAsync(string relativeFileName);

    Task WriteTextAsync(string relativeFileName, string content);

    Task<string?> ReadTextAsync(string relativeFileName);
    Task AppendTextAsync(string relativeFileName, string content);
}
