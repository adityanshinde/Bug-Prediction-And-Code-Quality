using System.Collections.Generic;
using System.Threading.Tasks;

public interface IBranchRepository
{
    Task InsertBranchesAsync(int projectId, IEnumerable<Branch> branches);
    Task<IEnumerable<Branch>> GetBranchesByProjectAsync(int projectId);
}
