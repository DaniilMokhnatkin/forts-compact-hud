using System;

namespace FortsSetup {
    // Managed adaptation of the BC7 decoder and tables from Sergii Kudlai's bcdec (Unlicense).
    // https://github.com/iOrange/bcdec/blob/93628fe5627102fe5187b7eeb99122dec6612c36/bcdec.h
    static class CursorBc7 {
        static readonly int[] ColorBits={4,6,5,7,5,7,7,5};
        static readonly int[] AlphaBits={0,0,0,0,6,8,7,5};
        static readonly int[][] Weights={
            new[]{0,21,43,64},
            new[]{0,9,18,27,37,46,55,64},
            new[]{0,4,9,13,17,21,26,30,34,38,43,47,51,55,60,64}
        };
        // The low 32 bits hold the 16 subset numbers (2 bits per texel). The high bits mark fix-up indices.
        static readonly ulong[] Partitions={
            // 2 subsets
            0x800150505050UL, 0x800140404040UL, 0x800154545454UL, 0x800154505040UL,
            0x800150404000UL, 0x800155545450UL, 0x800155545040UL, 0x800154504000UL,
            0x800150400000UL, 0x800155555450UL, 0x800155544000UL, 0x800154400000UL,
            0x800155555440UL, 0x800155550000UL, 0x800155555500UL, 0x800155000000UL,
            0x800155150100UL, 0x000500004054UL, 0x010115010000UL, 0x000500405054UL,
            0x000500004050UL, 0x010115050100UL, 0x010105010000UL, 0x800140505054UL,
            0x000500404050UL, 0x010105010100UL, 0x000514141414UL, 0x000505141450UL,
            0x010101155440UL, 0x010100555500UL, 0x000515014054UL, 0x000505414150UL,
            0x800144444444UL, 0x800155005500UL, 0x004111441144UL, 0x010105055050UL,
            0x000505500550UL, 0x010111114444UL, 0x800141144114UL, 0x800144111144UL,
            0x000515055054UL, 0x010101055040UL, 0x000505041050UL, 0x000505455150UL,
            0x000514414114UL, 0x800150050550UL, 0x800141411414UL, 0x004100141400UL,
            0x004100041504UL, 0x000500105410UL, 0x004110541000UL, 0x010104150400UL,
            0x800150410514UL, 0x800141051450UL, 0x000505415014UL, 0x000514054150UL,
            0x800141050514UL, 0x800141505014UL, 0x800140011554UL, 0x800154150140UL,
            0x800150505500UL, 0x000500555050UL, 0x000515151010UL, 0x800154540404UL,
            // 3 subsets
            0x8009aa685050UL, 0x01096a5a5040UL, 0x81015a5a4200UL, 0x80095450a0a8UL,
            0x8101a5a50000UL, 0x8009a0a05050UL, 0x80095555a0a0UL, 0x81015a5a5050UL,
            0x8101aa550000UL, 0x8101aa555500UL, 0x8041aaaa5500UL, 0x804190909090UL,
            0x804194949494UL, 0x8021a4a4a4a4UL, 0x8009a9a59450UL, 0x01092a0a4250UL,
            0x8009a5945040UL, 0x01090a425054UL, 0x8101a5a5a500UL, 0x800955a0a0a0UL,
            0x8009a8a85454UL, 0x01096a6a4040UL, 0x8041a4a45000UL, 0x05011a1a0500UL,
            0x00290050a4a4UL, 0x8101aaa59090UL, 0x014114696914UL, 0x044169691400UL,
            0x8101a08585a0UL, 0x8021aa821414UL, 0x840150a4a450UL, 0x81016a5a0200UL,
            0x8101a9a58000UL, 0x80095090a0a8UL, 0x8009a8a09050UL, 0x042124242424UL,
            0x044100aa5500UL, 0x050124924924UL, 0x030124499224UL, 0x840150a50a50UL,
            0x8041500aa550UL, 0x8009aaaa4444UL, 0x810166660000UL, 0x8021a5a0a5a0UL,
            0x800950a050a0UL, 0x804169286928UL, 0x804144aaaa44UL, 0x810166666600UL,
            0x8009aa444444UL, 0x800954a854a8UL, 0x802195809580UL, 0x802196969600UL,
            0x8021a85454a8UL, 0x810180959580UL, 0x8021aa141414UL, 0x840196960000UL,
            0x8021aaaa1414UL, 0x8401a05050a0UL, 0x8101a0a5a5a0UL, 0xa00196000000UL,
            0x800940804080UL, 0x9001a9a8a9a8UL, 0x8009aaaaaa44UL, 0x01092a4a5254UL,
        };

        struct Bits {
            ulong low,high;
            public Bits(byte[] data,int at){
                low=BitConverter.ToUInt64(data,at);
                high=BitConverter.ToUInt64(data,at+8);
            }
            public int Take(int count){
                int value=(int)(low&((1UL<<count)-1));
                low=(low>>count)|(high<<(64-count));
                high>>=count;
                return value;
            }
        }

        public static void Decode(byte[] data,int at,byte[] block,int[] endpoints,int[] indices){
            var bits=new Bits(data,at);
            int mode=0;
            while(mode<8&&bits.Take(1)==0)mode++;
            if(mode==8){Array.Clear(block,0,block.Length);return;}

            int subsets=mode==0||mode==2?3:mode==1||mode==3||mode==7?2:1;
            ulong partition=subsets==1?1UL<<32:Partitions[(subsets-2)*64+bits.Take(mode==0?4:6)];
            int rotation=mode==4||mode==5?bits.Take(2):0;
            bool swapIndices=mode==4&&bits.Take(1)!=0;
            int endpointCount=subsets*2,colorBits=ColorBits[mode],alphaBits=AlphaBits[mode];
            for(int c=0;c<3;c++)for(int e=0;e<endpointCount;e++)endpoints[e*4+c]=bits.Take(colorBits);
            if(alphaBits>0)for(int e=0;e<endpointCount;e++)endpoints[e*4+3]=bits.Take(alphaBits);

            bool hasPBits=(0xCB&(1<<mode))!=0;
            int shared=0;
            for(int e=0;e<endpointCount;e++){
                if(hasPBits&&(mode!=1||e%2==0))shared=bits.Take(1);
                for(int c=0;c<4;c++){
                    int precision=c==3?alphaBits:colorBits;
                    if(precision==0){endpoints[e*4+c]=255;continue;}
                    int value=endpoints[e*4+c];
                    if(hasPBits){value=(value<<1)|shared;precision++;}
                    value<<=8-precision;
                    endpoints[e*4+c]=value|(value>>precision);
                }
            }

            int primary=mode<=1?3:mode==6?4:2;
            int secondary=mode==4?3:mode==5?2:0;
            for(int p=0;p<16;p++)indices[p]=bits.Take(primary-(int)((partition>>(32+p))&1));
            for(int p=0;p<16;p++){
                int endpoint=(int)((partition>>(2*p))&3)*8;
                int colorWeight=Weights[primary-2][indices[p]],alphaWeight=colorWeight;
                if(secondary!=0){
                    int weight=Weights[secondary-2][bits.Take(secondary-(p==0?1:0))];
                    if(swapIndices)colorWeight=weight;
                    else alphaWeight=weight;
                }
                for(int c=0;c<4;c++){
                    int weight=c==3?alphaWeight:colorWeight;
                    int channel=c==3?3:2-c;
                    block[p*4+channel]=(byte)(((64-weight)*endpoints[endpoint+c]+weight*endpoints[endpoint+c+4]+32)>>6);
                }
                if(rotation!=0){
                    int scalar=p*4+3-rotation;
                    byte alpha=block[p*4+3];block[p*4+3]=block[scalar];block[scalar]=alpha;
                }
            }
        }
    }
}
