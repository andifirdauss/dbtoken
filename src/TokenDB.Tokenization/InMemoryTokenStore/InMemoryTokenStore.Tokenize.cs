using System.Globalization;
using TokenDB.Domain;

namespace TokenDB.Tokenization;

public sealed partial class InMemoryTokenStore
{
    /// <summary>Mempertahankan NULL dan string persis, lalu membuat kedua arah pemetaan dalam satu lock. Contoh: 0012 menjadi NIK_1, tetapi 12 mendapat token berbeda.</summary>
    public string? Tokenize(ScopeRequest request, string source, string table, string column, string? value)
    {
        lock (_gate)
        {
            var state = GetScope(request);
            var key = GetGroup(state, source, table, column);
            if (value is null) return null;
            if (value.Length > _limits.MaxValueLength) throw new ScopeException("TOKEN_VALUE_TOO_LARGE");
            var exists = state.Groups.TryGetValue(key, out var group);
            if (exists && group!.Forward.TryGetValue(value, out var existing)) return existing;

            var charge = 512L + 2L * value.Length + (exists ? 0 : GroupCharge);
            if (state.Count >= _limits.MaxEntriesPerScope || charge > _limits.BudgetBytes - _charged)
                throw new ScopeException("TOKEN_LIMIT_EXCEEDED");

            group ??= new GroupState();
            var next = checked(group.Sequence + 1);
            var token = $"{key.Group}_{next.ToString(CultureInfo.InvariantCulture)}";
            group.Forward.Add(value, token);
            try
            {
                group.Reverse.Add(token, value);
                if (!exists) state.Groups.Add(key, group);
            }
            catch
            {
                group.Forward.Remove(value);
                group.Reverse.Remove(token);
                throw;
            }
            group.Sequence = next;
            state.Count++;
            state.Charge += charge;
            _charged += charge;
            return token;
        }
    }
}
