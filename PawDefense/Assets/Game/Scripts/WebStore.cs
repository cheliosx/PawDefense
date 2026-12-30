#if UNITY_WEBGL && !UNITY_EDITOR
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace PawDefense
{
    sealed class WebStore : ISaveStore
    {
        [DllImport("__Internal")] static extern string PawRead(int slot);
        [DllImport("__Internal")] static extern int PawWrite(int slot, string data);

        readonly int offset;
        public WebStore(int index) { offset = index * 2; }

        public Task<string> Read(int slot)
        {
            var value = PawRead(offset + slot);
            if (value == null) throw new IOException();
            return Task.FromResult(value.Length == 0 ? null : value);
        }

        public Task Write(int slot, string data)
        {
            if (PawWrite(offset + slot, data) != 1) throw new IOException();
            return Task.CompletedTask;
        }
    }
}
#endif
