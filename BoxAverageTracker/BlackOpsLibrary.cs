using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace BoxAverageTracker
{
    public static class BlackOpsLibrary
    {
        // Read-only: PROCESS_VM_READ | PROCESS_QUERY_INFORMATION. Windows refuses
        // any write to the game through this handle; the tracker only reads.
        public const int C_PROCESS_ALL_ACCESS = 0x0010 | 0x0400;

        #region Imports

        [DllImport("kernel32.dll")]
        private static extern IntPtr OpenProcess(int _DwDesiredAccess, bool _InheritHandle, int _DwProcessId);

        [DllImport("user32.dll")]
        private static extern IntPtr SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow); //ShowWindow needs an IntPtr

        [DllImport("kernel32.dll")]
        private static extern bool ReadProcessMemory(int _HandleProcess, int _LpBaseAddress, byte[] _LpBuffer, int _DwSize, ref int _LpNumberOfBytesRead);

        [DllImport("user32.dll")]
        public static extern int SendMessage(IntPtr _HandleWindow, int _Msg, int _WParam, int _LParam);
        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();
        #endregion

        #region Members
        private static IEnumerable<IGame> SupportedGames => new IGame[]
        {
            new T5(),
            new T6()
        };

        public static Process m_BlackOpsProcess = null;
        public static IntPtr? m_ProcessHandle = IntPtr.Zero;
        public static IGame currentGame = null;
        #endregion

        #region Game Process
        public static Process BlackOpsProcess
        {
            get
            {
                // reset if dead
                if (m_BlackOpsProcess != null)
                {
                    try
                    {
                        DateTime exitTime = m_BlackOpsProcess.ExitTime;
                        m_BlackOpsProcess = null;
                    }
                    catch (Exception)
                    {
                    }
                }

                // find the process
                if (m_BlackOpsProcess == null)
                {
                    foreach (IGame game in SupportedGames)
                    {
                        Process process = game.GameProcess;
                        if (process != null)
                        {
                            m_BlackOpsProcess = process;

                            // handle needs to be valid for IsGame
                            if (BlackOpsHandle != IntPtr.Zero && game.IsGame)
                            {
                                currentGame = game;
                            }
                        }
                    }
                }

                return m_BlackOpsProcess;
            }
        }

        public static IntPtr? BlackOpsHandle
        {
            get
            {
                if (BlackOpsProcess == null)
                {
                    m_ProcessHandle = IntPtr.Zero;
                }
                if ((m_ProcessHandle == IntPtr.Zero || m_ProcessHandle == null) && BlackOpsProcess != null)
                {
                    m_ProcessHandle = OpenProcess(C_PROCESS_ALL_ACCESS, false, BlackOpsProcess.Id);
                }

                return m_ProcessHandle;
            }
        }
        #endregion

        #region Methods
        public static MapData GetMapData(int id)
        {
            foreach (var mapData in currentGame.MapData)
            {
                if (mapData.MapId == id)
                {
                    return mapData;
                }
            }

            return null;
        }

        public static int ReadInt(int address)
        {
            int bytesRead = 0;
            byte[] buffer = new byte[24];
            ReadProcessMemory((int)m_ProcessHandle, address, buffer, buffer.Length, ref bytesRead);
            return BitConverter.ToInt32(buffer, 0);
        }

        public static List<int> ReadInts(params int[] addresses)
        {
            var list = new List<int>(addresses.Length);
            foreach (var addr in addresses)
            {
                list.Add(ReadInt(addr));
            }

            return list;
        }

        public static string ReadString(int address, int maxLength = 256)
        {
            byte[] buffer = new byte[maxLength];
            int bytesRead = 0;

            if (!ReadProcessMemory((int)m_ProcessHandle, address, buffer, buffer.Length, ref bytesRead))
            {
                return "Unable to read";
            }

            int nullIndex = Array.IndexOf(buffer, (byte)0);
            if (nullIndex < 0)
            {
                nullIndex = bytesRead;
            }

            return Encoding.ASCII.GetString(buffer, 0, nullIndex);
        }

        public static bool IsGameClosed()
        {
            return BlackOpsProcess == null || BlackOpsProcess.HasExited || BlackOpsProcess.MainWindowHandle == IntPtr.Zero || BlackOpsHandle == null;
        }
        #endregion
    }
}