namespace AutoMake.Automation.Network;

public interface IProtocolCodec
{
	string Name { get; }

	byte[] Encode(string command, TcpCodecOptions options);

	string Decode(byte[] response, TcpCodecOptions options);
}
