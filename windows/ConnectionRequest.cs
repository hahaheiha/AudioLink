using System.Net;

namespace MicLink
{
    enum Transport { Lan=0, Tether=4, Direct=8 }

    // The byte used for pairing also fixes the direction and route on reconnect.
    sealed class ConnectionRequest
    {
        public readonly int Mode;
        public readonly Transport Route;
        public readonly byte Value;

        public ConnectionRequest(byte value)
        {
            Mode=value&3;
            Route=(Transport)(value&~3);
            Value=value;
        }

        public static ConnectionRequest Parse(int value,IPAddress peer)
        {
            if(value<0 || value>255) return null;
            var request=new ConnectionRequest((byte)value);
            if(request.Mode==0) return null;
            switch(request.Route)
            {
                case Transport.Lan:
                case Transport.Tether: return request;
                case Transport.Direct: return IPAddress.IsLoopback(peer)?request:null;
                default: return null;
            }
        }

        public string Address(IPAddress peer)
        {
            switch(Route)
            {
                case Transport.Tether: return "USB · "+peer;
                case Transport.Direct: return "USB";
                default: return peer.ToString();
            }
        }
    }
}
