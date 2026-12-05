using System;

namespace FortsSetup {
    // Reads the first mip of a 2D cursor texture into straight BGRA. Game output is still uncompressed.
    static class CursorDds {
        const string Damaged="Повреждена текстура DDS.";
        const string Unsupported="Нужна 2D-текстура DDS в формате RGB, RGBA, BC1, BC2, BC3 или BC7.";

        public static byte[] Decode(byte[] data,out int width,out int height){
            if(data==null||data.Length<128||Read(data,0)!=0x20534444||Read(data,4)!=124||Read(data,76)!=32)
                throw new ArgumentException(Damaged);
            height=Read(data,12);width=Read(data,16);
            if(width<1||height<1||width>1024||height>1024)throw new ArgumentException(Damaged);
            if((Read(data,112)&0x20FE00)!=0)throw new ArgumentException(Unsupported);

            int offset=128,format=0,bytes=0,alphaMode=0;
            bool rgba=false,alpha=true;
            int fourCC=Read(data,84);
            if((Read(data,80)&4)!=0){
                if(fourCC==0x30315844){ // DX10
                    if(data.Length<148)throw new ArgumentException(Damaged);
                    if(Read(data,132)!=3||(Read(data,136)&4)!=0||Read(data,140)!=1)throw new ArgumentException(Unsupported);
                    offset=148;
                    alphaMode=Read(data,144)&7;
                    switch(Read(data,128)){
                        case 28: case 29: bytes=4;rgba=true;break;
                        case 87: case 91: bytes=4;break;
                        case 88: case 93: bytes=4;alpha=false;break;
                        case 71: case 72: format=1;break;
                        case 74: case 75: format=2;break;
                        case 77: case 78: format=3;break;
                        case 98: case 99: format=7;break;
                    }
                }else{
                    switch(fourCC){
                        case 0x31545844: format=1;break; // DXT1
                        case 0x32545844: alphaMode=2;goto case 0x33545844;
                        case 0x33545844: format=2;break; // DXT3
                        case 0x34545844: alphaMode=2;goto case 0x35545844;
                        case 0x35545844: format=3;break; // DXT5
                    }
                }
            }else if((Read(data,80)&0x40)!=0&&fourCC==0){
                int r=Read(data,92),g=Read(data,96),b=Read(data,100);
                rgba=r==0xFF&&b==0xFF0000;
                bool bgra=r==0xFF0000&&b==0xFF;
                int bits=Read(data,88),alphaMask=Read(data,104);
                alpha=(Read(data,80)&1)!=0&&alphaMask!=0;
                if((rgba||bgra)&&g==0xFF00&&(bits==24||bits==32)&&
                    (!alpha||(bits==32&&alphaMask==unchecked((int)0xFF000000))))bytes=bits/8;
            }
            if(format==0&&bytes==0)throw new ArgumentException(Unsupported);

            byte[] pixels=format==0?DecodeRgb(data,offset,width,height,bytes,rgba,alpha):
                DecodeBlocks(data,offset,width,height,format);
            if(alphaMode==2){
                for(int i=0;i<pixels.Length;i+=4){
                    int a=pixels[i+3];
                    for(int c=0;c<3;c++)pixels[i+c]=a==0?(byte)0:(byte)Math.Min(255,(pixels[i+c]*255+a/2)/a);
                }
            }else if(alphaMode==3){
                for(int i=3;i<pixels.Length;i+=4)pixels[i]=255;
            }
            return pixels;
        }

        static int Read(byte[] data,int at){return BitConverter.ToInt32(data,at);}

        static byte[] DecodeRgb(byte[] data,int offset,int width,int height,int bytes,bool rgba,bool alpha){
            int row=width*bytes;
            int stride=(Read(data,8)&8)!=0?Read(data,20):row;
            if(stride<row||(long)stride*(height-1)+row>data.Length-offset)throw new ArgumentException(Damaged);
            var pixels=new byte[width*height*4];
            for(int y=0;y<height;y++)for(int x=0;x<width;x++){
                int from=offset+y*stride+x*bytes,to=(y*width+x)*4;
                pixels[to]=data[from+(rgba?2:0)];
                pixels[to+1]=data[from+1];
                pixels[to+2]=data[from+(rgba?0:2)];
                pixels[to+3]=alpha&&bytes==4?data[from+3]:(byte)255;
            }
            return pixels;
        }

        static byte[] DecodeBlocks(byte[] data,int offset,int width,int height,int format){
            int blocksWide=(width+3)/4,blocksHigh=(height+3)/4,blockBytes=format==1?8:16;
            if(blocksWide*blocksHigh*blockBytes>data.Length-offset)throw new ArgumentException(Damaged);
            var pixels=new byte[width*height*4];
            var block=new byte[64];
            var palette=new byte[16];
            var alphas=new byte[8];
            var endpoints=new int[24];
            var indices=new int[16];
            for(int y=0;y<height;y+=4)for(int x=0;x<width;x+=4){
                if(format==7)CursorBc7.Decode(data,offset,block,endpoints,indices);
                else DecodeBc123(data,offset,format,block,palette,alphas);
                int row=Math.Min(4,width-x)*4;
                for(int line=0;line<Math.Min(4,height-y);line++)
                    Buffer.BlockCopy(block,line*16,pixels,((y+line)*width+x)*4,row);
                offset+=blockBytes;
            }
            return pixels;
        }

        static void DecodeBc123(byte[] data,int offset,int format,byte[] block,byte[] colors,byte[] alphas){
            int at=offset+(format==1?0:8);
            int first=BitConverter.ToUInt16(data,at),second=BitConverter.ToUInt16(data,at+2);
            bool fourColors=format!=1||first>second;
            for(int c=0;c<3;c++){
                int shift=c==0?0:c==1?5:11;
                int mask=c==1?63:31;
                int a=(first>>shift)&mask,b=(second>>shift)&mask;
                colors[c]=(byte)((a*255+mask/2)/mask);
                colors[4+c]=(byte)((b*255+mask/2)/mask);
                colors[8+c]=(byte)(fourColors?((2*a+b)*255+mask*3/2)/(mask*3):((a+b)*255+mask)/(mask*2));
                colors[12+c]=(byte)(fourColors?((a+2*b)*255+mask*3/2)/(mask*3):0);
            }
            uint indices=BitConverter.ToUInt32(data,at+4);
            ulong alphaBits=format==1?0:BitConverter.ToUInt64(data,offset);
            if(format==3){
                int a=data[offset],b=data[offset+1];
                alphas[0]=(byte)a;alphas[1]=(byte)b;
                int steps=a>b?7:5;
                for(int i=1;i<steps;i++)alphas[i+1]=(byte)(((steps-i)*a+i*b)/steps);
                if(steps==5){alphas[6]=0;alphas[7]=255;}
                alphaBits>>=16;
            }
            for(int p=0;p<16;p++){
                int index=(int)(indices&3);
                Buffer.BlockCopy(colors,index*4,block,p*4,3);
                block[p*4+3]=format==1?(byte)(!fourColors&&index==3?0:255):
                    format==2?(byte)(((alphaBits>>(p*4))&15)*17):alphas[(int)((alphaBits>>(p*3))&7)];
                indices>>=2;
            }
        }
    }
}
