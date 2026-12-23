// tools/HudFonts/make.py가 만든 파일이다. 손으로 고치지 않는다.
namespace RiggedScale.Core
{
    /// <summary>글꼴마다의 글자 폭 (글자 크기 1000에 대한 값). 글꼴 파일은 Resources/Fonts에 있다.</summary>
    static class HudFontData
    {
        public static readonly int[] SansAscii = { 236, 320, 493, 632, 601, 974, 721, 268, 338, 338, 601, 600, 310, 403, 310, 460, 600, 600, 600, 600, 600, 600, 600, 600, 600, 600, 330, 330, 600, 600, 600, 500, 903, 685, 667, 651, 697, 607, 585, 719, 724, 432, 559, 696, 530, 819, 724, 714, 656, 714, 674, 624, 584, 694, 650, 973, 673, 649, 607, 334, 460, 334, 600, 556, 600, 569, 608, 517, 608, 562, 361, 552, 596, 286, 286, 577, 303, 894, 596, 564, 608, 608, 404, 504, 383, 596, 538, 841, 560, 534, 518, 372, 402, 372, 600 };
        public const string SansOther = "·×°±−–—…“”‘’←→↑↓▲▼◀▶●○★☆◆◇■□①②③④⑤";
        public static readonly int[] SansOtherWidth = { 358, 600, 470, 600, 600, 588, 780, 897, 535, 535, 300, 300, 900, 900, 900, 900, 1000, 1000, 1000, 1000, 1000, 1000, 1000, 1000, 1000, 1000, 1000, 1000, 1000, 1000, 1000, 1000, 1000 };
        public static readonly int[] SansHangulWidth = { 892 };
        public const string SansHangul = null;         // 현대 한글 11172자가 다 있고 폭이 같다
        public const string SansHangulPick = null;
        public static readonly int[] BlackAscii = { 300, 308, 370, 754, 551, 862, 795, 260, 423, 423, 518, 480, 270, 480, 267, 508, 600, 600, 600, 600, 600, 600, 600, 600, 600, 600, 307, 310, 444, 480, 444, 421, 816, 731, 710, 600, 774, 636, 564, 720, 780, 360, 439, 712, 546, 973, 786, 756, 708, 756, 738, 692, 600, 728, 722, 985, 710, 672, 707, 429, 508, 429, 493, 480, 0, 680, 714, 551, 714, 678, 430, 643, 714, 360, 360, 672, 371, 1025, 714, 708, 714, 714, 450, 631, 437, 708, 624, 960, 648, 624, 636, 455, 388, 455, 600 };
        public const string BlackOther = "×“”‘’";
        public static readonly int[] BlackOtherWidth = { 600, 514, 514, 273, 266 };
        public static readonly int[] BlackHangulWidth = { 840, 820, 835, 860, 822, 830, 839, 842, 837, 862, 870, 850, 823, 832, 843, 852, 845, 834, 836, 838, 821, 815, 829, 825, 824, 872, 866, 844, 810, 900, 841, 819, 880, 817, 833, 853, 849, 859, 812, 855, 847, 1023, 814, 800, 802, 871, 826, 898 };
        public const string BlackHangul =
            "가각간갇갈갉갊갋감갑값갓갔강갖갗같갚갛개객갠갣갤갬갭갯갰갱갸갹갼걀걋걍걔걘걜걥거걱건걷걸걺검겁것겄겅겆겉겊겋게겐겔겜겝겟겠겡겨격겪견겯결겷겸겹겻겼경곁계곈곌곕곗고곡곤곧골곪곬곯곰곱곳공곶과곽관괄괆괌괍" +
            "괏괐광괘괜괠괢괩괬괭괴괵괸괼굄굅굇굉교굔굘굠굡굣굥구국군굳굴굵굶굻굼굽굿궁궂궈궉권궐궜궝궤궷궸귀귁귄귈귐귑귓귕규균귤귬그극근귿글긁긂긇금급긋긍긓긔기긱긴긷길긺김깁깃깄깅깆깊까깍깎깐깔깖깜깝깟깠깡깥깨깩" +
            "깬깯깰깸깹깻깼깽꺄꺅꺆꺌꺍꺼꺽꺾껀껄껌껍껏껐껑껓껕께껙껜껨껫껭껴껸껼꼇꼈꼉꼍꼐꼬꼭꼰꼲꼳꼴꼼꼽꼿꽁꽂꽃꽅꽈꽉꽐꽜꽝꽤꽥꽸꽹꾀꾄꾈꾐꾑꾕꾜꾸꾹꾼꿀꿇꿈꿉꿋꿍꿎꿔꿘꿜꿨꿩꿰꿱꿴꿸뀀뀁뀄뀌뀐뀔뀜뀝뀨뀰뀻끄끅" +
            "끈끊끌끎끓끔끕끗끙끝끼끽낀낄낌낍낏낑나낙낚난낟날낡낢남납낫났낭낮낯낱낳내낵낸낻낼냄냅냇냈냉냐냑냔냗냘냠냡냣냥냬너넉넋넌넏널넒넓넘넙넛넜넝넢넣네넥넨넫넬넴넵넷넸넹녀녁년녇녈념녑녔녕녘녜녠녱노녹논놀놁놂놈" +
            "놉놋농놑높놓놔놘놜놨놰뇄뇌뇐뇔뇜뇝뇟뇡뇨뇩뇬뇰뇸뇹뇻뇽누눅눈눋눌눍눔눕눗눙눝눠눴눼뉘뉜뉠뉨뉩뉴뉵뉻뉼늄늅늉느늑는늗늘늙늚늠늡늣능늦늧늪늬늰늴늼닁니닉닌닏닐닒님닙닛닝닢다닥닦단닫달닭닮닯닳담답닷닸당닺닻" +
            "닽닿대댁댄댈댐댑댓댔댕댜댠더덕덖던덛덜덞덟덤덥덧덩덫덮데덱덴델뎀뎁뎃뎄뎅뎌뎐뎔뎠뎡뎨뎬도독돈돋돌돎돐돔돕돗동돛돝돠돤돨돼됐되된될됨됩됫됭됴두둑둔둗둘둚둠둡둣둥둬뒀뒈뒙뒝뒤뒨뒬뒵뒷뒹듀듄듈듐듕드득든듣들" +
            "듦듬듭듯등듸디딕딘딛딜딤딥딧딨딩딪딮따딱딴딷딸땀땁땃땄땅땋때땍땐땔땜땝땟땠땡떠떡떤떨떪떫떰떱떳떴떵떻떼떽뗀뗄뗌뗍뗏뗐뗑뗘뗬또똑똔똘똠똡똣똥똬똭똰똴뙇뙈뙜뙤뙨뚜뚝뚠뚤뚧뚫뚬뚱뛔뛰뛴뛸뜀뜁뜅뜨뜩뜬뜯뜰뜳뜸" +
            "뜹뜻뜽뜾띄띈띌띔띕띠띤띨띰띱띳띵라락란랃랄람랍랏랐랑랒랖랗래랙랜랟랠램랩랫랬랭랲랴략랸럇량럔러럭런럲럳럴럼럽럿렀렁렇레렉렌렐렘렙렛렜렝려력련렫렬렴렵렷렸령례롄롑롓로록론롣롤롬롭롯롱롸롹롼뢍뢔뢨뢰뢴뢸룀" +
            "룁룃룅료룐룔룝룟룡루룩룬룰룸룹룻룽뤄뤘뤠뤤뤼뤽륀륄륌륏륑류륙륜률륨륩륫륭르륵른를름릅릇릉릊릍릎리릭린릴림립릿링마막만많맏말맑맒맘맙맛맜망맞맟맡맣매맥맨맫맬맴맵맷맸맹맺먀먁먄먈먕머먹먼멀멂멈멉멋멍멎멓메" +
            "멕멘멜멤멥멧멨멩며멱면멸몃몄명몇몋몌모목몫몬몰몱몲몸몹못몽뫄뫈뫘뫙뫠뫴뫼묀묄묍묏묑묘묜묠묩묫무묵묶문묻물묽묾뭄뭅뭇뭉뭍뭏뭐뭔뭘뭡뭣뭥뭬뮈뮊뮌뮐뮤뮨뮬뮴뮷뮹므믁믄믈믐믓믕믜미믹민믿밀밂밈밉밋밌밍및밑바박" +
            "밖밗반받발밝밞밟밤밥밧방밭배백밴밷밸뱀뱁뱃뱄뱅뱉뱌뱍뱐뱜뱝뱡버벅번벋벌벎범법벗벙벚베벡벤벧벨벰벱벳벴벵벼벽변별볌볍볏볐병볕볘볜보복볶본볻볼볿봄봅봇봉봐봔봣봤봥봬뵀뵈뵉뵌뵐뵘뵙뵤뵨뵴부북분붇불붉붊붐붑붓" +
            "붕붙붚붜붤붰붴붸뷁뷔뷕뷘뷜뷩뷰뷴뷸븀븃븅브븍븐블븜븝븟븡븨비빅빈빋빌빎빔빕빗빙빚빛빠빡빤빧빨빪빰빱빳빴빵빻빼빽뺀뺄뺌뺍뺏뺐뺑뺘뺙뺜뺨뻐뻑뻔뻗뻘뻠뻣뻤뻥뻬뼁뼈뼉뼘뼙뼛뼜뼝뽀뽁뽄뽈뽐뽑뽓뽕뾔뾰뾱뿅뿌뿍뿐뿔" +
            "뿜뿟뿡쀼쁑쁘쁜쁠쁨쁩삐삑삔삘삠삡삣삥사삭삯산삳살삵삶삼삽삿샀상샅새색샌샏샐샘샙샛샜생샤샥샨샬샴샵샷샹샾섀섁섄섈섐섕서석섞섟선섣설섦섧섬섭섯섰성섶세섹센섿셀셈셉셋셌셍셔셕션셜셤셥셧셨셩셰셴셸솀솁솅소속솎" +
            "손솓솔솖솜솝솟송솥솨솩솬솰솽쇄쇈쇌쇔쇗쇘쇠쇤쇨쇰쇱쇳쇵쇼쇽숀숄숌숍숏숑숔숖수숙순숟술숨숩숫숭숯숱숲숴쉈쉐쉑쉔쉘쉠쉥쉬쉭쉰쉴쉼쉽쉿슁슈슉슌슐슘슛슝스슥슨슬슭슴습슷승슼시식신싣실싥싫심십싯싱싳싴싶싸싹싻싼" +
            "싿쌀쌈쌉쌌쌍쌓쌔쌕쌘쌜쌤쌥쌨쌩쌰썅써썩썬썰썲썸썹썼썽쎄쎈쎌쎔쎠쎤쎵쎼쏀쏘쏙쏜쏟쏠쏢쏨쏩쏭쏴쏵쏸쏼쐈쐐쐤쐬쐰쐴쐼쐽쑈쑝쑤쑥쑨쑬쑴쑵쑹쒀쒐쒔쒜쒬쒸쒼쓩쓰쓱쓴쓸쓺쓿씀씁씃씅씈씌씐씔씜씨씩씬씰씸씹씻씽씿앀아악" +
            "안앉않앋알앍앎앓암압앗았앙앜앝앞애액앤앨앰앱앳앴앵야약얀얄얇얌얍얏양얕얗얘얜얠얩얬얭어억언얹얻얼얽얾엄업없엇었엉엊엌엎에엑엔엘엠엡엣엥여역엮연열엶엷염엽엾엿였영옅옆옇예옌옏옐옘옙옛옜옝오옥옦온옫올옭옮" +
            "옰옳옴옵옷옹옻와왁완왈왐왑왓왔왕왘왜왝왠왬왭왯왰왱외왹왼욀욈욉욋욍요욕욘욜욤욥욧용우욱운욷울욹욺움웁웃웅웇워웍원월웜웝웟웠웡웨웩웬웰웸웹웻웽위윅윈윌윔윕윗윙유육윤율윰윱윳융윷으윽윾은을읊음읍읏응읒읓읔" +
            "읕읖읗의읜읠읨읩읫읭이익인읻일읽읾잃임입잇있잉잊잌잍잎자작잔잖잗잘잚잠잡잣잤장잦재잭잰잴잼잽잿쟀쟁쟈쟉쟌쟎쟐쟘쟝쟤쟨쟬쟵저적전젇절젉젊점접젓정젖제젝젠젤젬젭젯젱져젼졀졈졉졌졍졔조족존졸졺좀좁좃종좆좇좋" +
            "좌좍좔좝좟좡좨좬좼좽죄죈죌죔죕죗죙죠죡죤죵주죽준줄줅줆줌줍줏중줘줬줴쥐쥑쥔쥘쥠쥡쥣쥬쥰쥴쥼즈즉즌즐즒즘즙즛증즤지직진짇질짊짐집짓징짖짙짚짜짝짠짢짣짤짧짬짭짯짰짱짲째짹짼쨀쨈쨉쨋쨌쨍쨔쨘쨩쩌쩍쩐쩔쩜쩝쩟" +
            "쩠쩡쩨쩽쪄쪘쪼쪽쫀쫃쫄쫌쫍쫏쫑쫒쫓쫘쫙쫠쫬쫴쬈쬐쬔쬘쬠쬡쬱쭁쭈쭉쭌쭐쭘쭙쭝쭤쭸쭹쮓쮜쮸쯔쯤쯧쯩찌찍찐찓찔찜찝찟찡찢찧차착찬찮찰참찹찻찼창찾채책챈챌챔챕챗챘챙챠챤챦챨챰챵처척천철첨첩첫첬청체첵첸첼쳄쳅쳇" +
            "쳉쳐쳔쳤쳬쳰촁초촉촌촐촘촙촛총촤촥촨촬촹쵀최쵠쵤쵬쵭쵯쵱쵸춈춍추축춘출춤춥춧충춰췄췌췍췐췟취췬췰췸췹췻췽츄츈츌츔츙츠측츤츨츰츱츳층치칙친칟칠칡칢침칩칫칭칮칰카칵칸칻칼캄캅캇캉캌캐캑캔캘캠캡캣캤캥캨캬캭" +
            "캰컁컄커컥컨컫컬컴컵컷컸컹케켁켄켈켐켑켓켕켘켜켠켤켬켭켯켰켱켸코콕콘콛콜콤콥콧콩콰콱콴콸쾀쾃쾅쾌쾡쾨쾰쿄쿈쿠쿡쿤쿨쿰쿱쿳쿵쿼쿽퀀퀄퀌퀑퀘퀜퀠퀭퀴퀵퀸퀼큄큅큇큉큐큔큘큠크큭큰큲클큼큽킁킄키킥킨킬킴킵킷킹" +
            "킼타탁탄탇탈탉탐탑탓탔탕태택탠탤탬탭탯탰탱탸턍터턱턴털턺턻텀텁텃텄텅테텍텐텔템텝텟텡텨텬텼톄톈토톡톤톧톨톰톱톳통톺톼퇀퇘퇴퇸퇻툇툉툐투툭툰툴툶툼툽툿퉁퉈퉜퉤퉷튀튁튄튈튐튑튕튜튠튤튬튱트특튼튿틀틂틈틉틋" +
            "틔틘틜틤틥티틱틴틸팀팁팃팅파팍팎판팓팔팖팜팝팟팠팡팤팥패팩팬팯팰팸팹팻팼팽퍄퍅퍼퍽펀펄펌펍펏펐펑페펙펜펠펨펩펫펭펴펵편펼폄폅폈평폐폘폡폣포폭폰폴폼폽폿퐁퐈퐉퐝푀푄표푠푤푭푯푸푹푼푿풀풂품풉풋풍풔풩퓌퓐" +
            "퓔퓜퓟퓨퓬퓰퓸퓻퓽프픈플픔픕픗피픽핀필핌핍핏핑하학한할핥함합핫항핰핳해핵핸핻핼햄햅햇했행햏햐햔햣향허헉헌헐헒헗험헙헛헝헠헡헤헥헨헬헴헵헷헹헿혀혁현혈혐협혓혔형혜혠혤혭호혹혼홀홅홈홉홋홍홑화확환활홥홧홨" +
            "황홰홱홴횃횅회획횐횔횝횟횡효횬횰횹횻횽후훅훈훌훑훔훕훗훙훠훤훨훰훵훼훽휀휄휑휘휙휜휠휨휩휫휭휴휵휸휼흄흇흉흐흑흔흖흗흘흙흝흠흡흣흥흩희흰흴흼흽힁히힉힌힐힘힙힛힝힣";
        public const string BlackHangulPick =
            "CQQQQQQQQQQQQQQQQQQLLLLDPLDKLC\\\\L\\\\LLDLBFFNAcNFALNANNNLLDPLDKLBFFFNAAFFALFFLLLLDAAAGAALAAAAAACCCCCCC" +
            "CCCddKDDKDBBBFBBFBBAAAAAAGGGAHHHHAAGAAEBBFABDKDEBBFBBFBAAAAAAAGAAHHAAAAHBB]]gAcNFALFANXCCCCCCCCCCCDD" +
            "DDKJDK^KXRRAA]BBBFEBFABBBDDDJKD]BFFHFBDAAAAAAAAAAAAACCCCCDDDDBBFEBBAAAAAHAAAAAEBFABDDDKDDaEBFEBAAAAA" +
            "AAAAHAAAAA]BBFEBFBCCCCCCCCCCCCCCCCCAAAALHALDAQCCRARRRRAFBDBBFBBEBFABEBAAAALHALDABBBEFEEAEEAAAAAAAAAA" +
            "AAAAAASCSCDKUBWBBFBAAAAAAAAAGGAHAAAGAAEADUBWBBAAAAAAAAGGAAAAAAAAAAAEBWBBEBBBFMEBFBECIIIICCCCCCCCICCC" +
            "CCDAALHALDAC\\BBBBEFBBBBFBFEDABLAALLABBFABDAAAAAAALHOAOAAICSDKEBFEEFEAHAAOAAHOAOUADDDUBNBFBAAAHAOAAOA" +
            "AHOAOEBEMEFEBNKBFECIICCCCIICCDDDKJDDKDBEEFBBEEFHEBDDDKJDDKDBHAHHAAAAACCCRRDKBEAHHAAAAADBEFBBBOHHAAAA" +
            "AAAABEFBBBEFEBFBCIICCCCIICCChDDDJKDDDKDDCIIISDBEENBFBBFABAaDDKDDDKDBEEBFEEFAEaDDDAAAAAAAAAiIIT^DNEFM" +
            "MFjQAAAAAQAAAAAAABADDNBBFMFMQAAAAAAAAAAAAAAAAQABEEFBBFBTIIIICCCIICCIICCCBBBDFBEFABNTIICSMEEFBEEFENBB" +
            "BBFBEFABEEEFFAEFBBAAAAAHAGAAeICCR^DEBNBFBAAAAAAAAAGHHAGAAAAAUBNBFBBUBBNAAAAAAAAAHGAeEEEEEFBEEFDEFBCC" +
            "CCCICCCCIICICDDDDKDJDDDDRSSIIIBBBEFMEEFENDDDDFDJDDDBBBFEEFAEBDDHGGGOHHOAAO\\IIIR^DFEENUBAGOHGGGHHHAAA" +
            "OAOUNAEDBUEENEAGHOAOHGGHOAAOEBBBEFMBBFBNFICCCCCCCCCCCJJJKJJJKJICSCEBBEFEFAEJJEBEEFAMHGGHOOGOBHGOHGGH" +
            "OAOHOQGHOOBBBFEEFEkC_CCCCCCCCCCCZPPPJPPPJPVCCACCCCCZPPJPPlBBDBEFMBBBFLBEZPPPJPPPJPmBBFBBFLBZPJPPPAAA" +
            "AGHHGGAGHITTATKDKfDDEMNMMFMAAAHGGAGGGAAAGHGGAGAHGUAKDDKfDUMMNMMFMAAAHGAGAAAHAGGAGGBBBEFBFBBFBBBECCCC" +
            "CCCCCCCJDDKDDKDCCBBBFMBBABJDKDBBBJDAAAAHHAAACSSASJJBENBBAAAAAHAAABB_JDBEAAAAHHHAAAAABENBBBBFBBFBFBCI" +
            "IIIICCCCIICIIICIDDDKDDDKDCIIAASSISAADDKJKDBEE_EFBBEEDFHENBEDDDKDJDDBEEEFBBEEDFHEBBBDDDKDDDDDAAAAAHHH" +
            "LHAAAAAITT_IITIIIKKKDJKDDEMMNEEFEAAAHAAAAAAAAHHHAAAAAEMMNEEFDEDKKKDJKDEMMNEEFEAAAHAAAAAAAAAHHAAAAAAA" +
            "HAAEMNEEFEEMMEFBBNEEFHENEBECWWWWFCWWWWWW[PPJPPPJPCCCFACC[PJDBVVbXBVVVXVX[PPJPPPPBVXVVLV[AAAHHGGAGGAH" +
            "QTATTTKKDDFMNMMFMAAAGAAAHHHGGAGUADUMBNMMFAAHGAAAHHGGAGEBVVbXVVVXVXVbCCCCCCCCCCCCCJJJKJJJZJCCCBBBFBBF" +
            "LBJJBLAAAAHAAAAAACSCSJnBUNUUAAAAAHAAAB_UDBAAAAABBBBFBBXBFBCGGGGGGGGGG[JJZJJJZJCQALQQBYYRYXCDX[JJZJJJ" +
            "JBYD[JJAAAHGGAGQTTAT^FMNMMFMAGGAAAHGGAGFADDAJFMNMMFMAAHGGAAAHGGAGBYYoRYYYYRYNYCCCCCCCCCCAAALHALDAARR" +
            "RRRBBBEFEEFHEAAALHALAA`BFEBFHBAAAAAAGGAGCCCRCCCDDBFAAAAAAGGAGEBBFBBDDKDEBBFBBABAAAGAAAGAGGGG`BBFEBFB" +
            "BCCCTCCTCCCTAAALHALDARCBBBFBBBBFLBAAALHALA`BLAAAOOAQAOAAACTDBBBFBAAOOQAAOAABpDDBBBFEMBAOQAAAOOOQQOOA" +
            "BBFEBEBBFMBFMCIIIICCIIIIIICDDDJKDDDKDCSEEEFEEFAEDDDKDDDDBBBFEEAEDKDDAGGHAAAACCIBBAGHAAAGGAHAAAAAUBUB" +
            "NEFAGHAAAAGHAAABEEFEEFECIICCIIIIICDJJDKDJKKJDCIISMEEFBNEEFEEBDJJKDJKJDBEEFEEFAEDJKJAAAAAAAAAARRRSSRS" +
            "SDDDDABBBFEFEAAAAAAAAAFAAAAABBFBEDAALABBBFEEFEAAAFAAAAAAAAAOAAAAAA`BLBEE`EEFEEFEB";
        public static readonly int[] SerifAscii = { 226, 309, 392, 533, 514, 871, 735, 201, 352, 352, 437, 530, 300, 321, 300, 350, 493, 493, 493, 493, 493, 493, 493, 493, 493, 493, 300, 300, 530, 530, 530, 445, 885, 642, 607, 602, 672, 577, 558, 651, 761, 358, 367, 658, 564, 873, 719, 680, 573, 680, 635, 502, 600, 710, 635, 936, 624, 593, 538, 330, 350, 330, 530, 521, 0, 501, 564, 479, 557, 519, 339, 510, 586, 292, 282, 546, 291, 874, 590, 536, 572, 549, 422, 432, 327, 569, 500, 758, 502, 497, 448, 341, 267, 341, 530 };
        public const string SerifOther = "×–—…“”‘’";
        public static readonly int[] SerifOtherWidth = { 530, 521, 821, 960, 423, 423, 214, 214 };
        public static readonly int[] SerifHangulWidth = { 880, 851, 858, 861, 820, 680 };
        public const string SerifHangul =
            "가각간갇갈갉갊감갑값갓갔강갖갗같갚갛개객갠갤갬갭갯갰갱갸갹갼걀걋걍걔걘걜거걱건걷걸걺검겁것겄겅겆겉겊겋게겐겔겜겝겟겠겡겨격겪견겯결겸겹겻겼경곁계곈곌곕곗고곡곤곧골곪곬곯곰곱곳공곶과곽관괄괆괌괍괏광괘괜" +
            "괠괩괬괭괴괵괸괼굄굅굇굉교굔굘굡굣구국군굳굴굵굶굻굼굽굿궁궂궈궉권궐궜궝궤궷귀귁귄귈귐귑귓규균귤그극근귿글긁금급긋긍긔기긱긴긷길긺김깁깃깅깆깊까깍깎깐깔깖깜깝깟깠깡깥깨깩깬깰깸깹깻깼깽꺄꺅꺌꺼꺽꺾껀껄" +
            "껌껍껏껐껑께껙껜껨껫껭껴껸껼꼇꼈꼍꼐꼬꼭꼰꼲꼴꼼꼽꼿꽁꽂꽃꽈꽉꽐꽜꽝꽤꽥꽹꾀꾄꾈꾐꾑꾕꾜꾸꾹꾼꿀꿇꿈꿉꿋꿍꿎꿔꿜꿨꿩꿰꿱꿴꿸뀀뀁뀄뀌뀐뀔뀜뀝뀨끄끅끈끊끌끎끓끔끕끗끙끝끼끽낀낄낌낍낏낑나낙낚난낟날낡낢남" +
            "납낫났낭낮낯낱낳내낵낸낼냄냅냇냈냉냐냑냔냘냠냥너넉넋넌널넒넓넘넙넛넜넝넣네넥넨넬넴넵넷넸넹녀녁년녈념녑녔녕녘녜녠노녹논놀놂놈놉놋농높놓놔놘놜놨뇌뇐뇔뇜뇝뇟뇨뇩뇬뇰뇹뇻뇽누눅눈눋눌눔눕눗눙눠눴눼뉘뉜뉠뉨" +
            "뉩뉴뉵뉼늄늅늉느늑는늘늙늚늠늡늣능늦늪늬늰늴니닉닌닐닒님닙닛닝닢다닥닦단닫달닭닮닯닳담답닷닸당닺닻닿대댁댄댈댐댑댓댔댕댜더덕덖던덛덜덞덟덤덥덧덩덫덮데덱덴델뎀뎁뎃뎄뎅뎌뎐뎔뎠뎡뎨뎬도독돈돋돌돎돐돔돕돗" +
            "동돛돝돠돤돨돼됐되된될됨됩됫됴두둑둔둘둠둡둣둥둬뒀뒈뒝뒤뒨뒬뒵뒷뒹듀듄듈듐듕드득든듣들듦듬듭듯등듸디딕딘딛딜딤딥딧딨딩딪따딱딴딸땀땁땃땄땅땋때땍땐땔땜땝땟땠땡떠떡떤떨떪떫떰떱떳떴떵떻떼떽뗀뗄뗌뗍뗏뗐뗑" +
            "뗘뗬또똑똔똘똥똬똴뙈뙤뙨뚜뚝뚠뚤뚫뚬뚱뛔뛰뛴뛸뜀뜁뜅뜨뜩뜬뜯뜰뜸뜹뜻띄띈띌띔띕띠띤띨띰띱띳띵라락란랄람랍랏랐랑랒랖랗래랙랜랠램랩랫랬랭랴략랸럇량러럭런럴럼럽럿렀렁렇레렉렌렐렘렙렛렝려력련렬렴렵렷렸령례" +
            "롄롑롓로록론롤롬롭롯롱롸롼뢍뢨뢰뢴뢸룀룁룃룅료룐룔룝룟룡루룩룬룰룸룹룻룽뤄뤘뤠뤼뤽륀륄륌륏륑류륙륜률륨륩륫륭르륵른를름릅릇릉릊릍릎리릭린릴림립릿링마막만많맏말맑맒맘맙맛망맞맡맣매맥맨맬맴맵맷맸맹맺먀먁" +
            "먈먕머먹먼멀멂멈멉멋멍멎멓메멕멘멜멤멥멧멨멩며멱면멸몃몄명몇몌모목몫몬몰몲몸몹못몽뫄뫈뫘뫙뫼묀묄묍묏묑묘묜묠묩묫무묵묶문묻물묽묾뭄뭅뭇뭉뭍뭏뭐뭔뭘뭡뭣뭬뮈뮌뮐뮤뮨뮬뮴뮷므믄믈믐믓미믹민믿밀밂밈밉밋밌밍" +
            "및밑바박밖밗반받발밝밞밟밤밥밧방밭배백밴밸뱀뱁뱃뱄뱅뱉뱌뱍뱐뱝버벅번벋벌벎범법벗벙벚베벡벤벧벨벰벱벳벴벵벼벽변별볍볏볐병볕볘볜보복볶본볼봄봅봇봉봐봔봤봬뵀뵈뵉뵌뵐뵘뵙뵤뵨부북분붇불붉붊붐붑붓붕붙붚붜붤" +
            "붰붸뷔뷕뷘뷜뷩뷰뷴뷸븀븃븅브븍븐블븜븝븟비빅빈빌빎빔빕빗빙빚빛빠빡빤빨빪빰빱빳빴빵빻빼빽뺀뺄뺌뺍뺏뺐뺑뺘뺙뺨뻐뻑뻔뻗뻘뻠뻣뻤뻥뻬뼁뼈뼉뼘뼙뼛뼜뼝뽀뽁뽄뽈뽐뽑뽕뾔뾰뿅뿌뿍뿐뿔뿜뿟뿡쀼쁑쁘쁜쁠쁨쁩삐삑삔삘" +
            "삠삡삣삥사삭삯산삳살삵삶삼삽삿샀상샅새색샌샐샘샙샛샜생샤샥샨샬샴샵샷샹섀섄섈섐섕서석섞섟선섣설섦섧섬섭섯섰성섶세섹센셀셈셉셋셌셍셔셕션셜셤셥셧셨셩셰셴셸솅소속솎손솔솖솜솝솟송솥솨솩솬솰솽쇄쇈쇌쇔쇗쇘쇠" +
            "쇤쇨쇰쇱쇳쇼쇽숀숄숌숍숏숑수숙순숟술숨숩숫숭숯숱숲숴쉈쉐쉑쉔쉘쉠쉥쉬쉭쉰쉴쉼쉽쉿슁슈슉슐슘슛슝스슥슨슬슭슴습슷승시식신싣실싫심십싯싱싶싸싹싻싼쌀쌈쌉쌌쌍쌓쌔쌕쌘쌜쌤쌥쌨쌩썅써썩썬썰썲썸썹썼썽쎄쎈쎌쏀쏘" +
            "쏙쏜쏟쏠쏢쏨쏩쏭쏴쏵쏸쐈쐐쐤쐬쐰쐴쐼쐽쑈쑤쑥쑨쑬쑴쑵쑹쒀쒔쒜쒸쒼쓩쓰쓱쓴쓸쓺쓿씀씁씌씐씔씜씨씩씬씰씸씹씻씽아악안앉않알앍앎앓암압앗았앙앝앞애액앤앨앰앱앳앴앵야약얀얄얇얌얍얏양얕얗얘얜얠얩어억언얹얻얼얽" +
            "얾엄업없엇었엉엊엌엎에엑엔엘엠엡엣엥여역엮연열엶엷염엽엾엿였영옅옆옇예옌옐옘옙옛옜오옥온올옭옮옰옳옴옵옷옹옻와왁완왈왐왑왓왔왕왜왝왠왬왯왱외왹왼욀욈욉욋욍요욕욘욜욤욥욧용우욱운울욹욺움웁웃웅워웍원월웜" +
            "웝웠웡웨웩웬웰웸웹웽위윅윈윌윔윕윗윙유육윤율윰윱윳융윷으윽은을읊음읍읏응읒읓읔읕읖읗의읜읠읨읫이익인일읽읾잃임입잇있잉잊잎자작잔잖잗잘잚잠잡잣잤장잦재잭잰잴잼잽잿쟀쟁쟈쟉쟌쟎쟐쟘쟝쟤쟨쟬저적전절젊점접" +
            "젓정젖제젝젠젤젬젭젯젱져젼졀졈졉졌졍졔조족존졸졺좀좁좃종좆좇좋좌좍좔좝좟좡좨좼좽죄죈죌죔죕죗죙죠죡죤죵주죽준줄줅줆줌줍줏중줘줬줴쥐쥑쥔쥘쥠쥡쥣쥬쥰쥴쥼즈즉즌즐즘즙즛증지직진짇질짊짐집짓징짖짙짚짜짝짠짢" +
            "짤짧짬짭짯짰짱째짹짼쨀쨈쨉쨋쨌쨍쨔쨘쨩쩌쩍쩐쩔쩜쩝쩟쩠쩡쩨쩽쪄쪘쪼쪽쫀쫄쫌쫍쫏쫑쫓쫘쫙쫠쫬쫴쬈쬐쬔쬘쬠쬡쭁쭈쭉쭌쭐쭘쭙쭝쭤쭸쭹쮜쮸쯔쯤쯧쯩찌찍찐찔찜찝찡찢찧차착찬찮찰참찹찻찼창찾채책챈챌챔챕챗챘챙챠챤" +
            "챦챨챰챵처척천철첨첩첫첬청체첵첸첼쳄쳅쳇쳉쳐쳔쳤쳬쳰촁초촉촌촐촘촙촛총촤촨촬촹최쵠쵤쵬쵭쵯쵱쵸춈추축춘출춤춥춧충춰췄췌췐취췬췰췸췹췻췽츄츈츌츔츙츠측츤츨츰츱츳층치칙친칟칠칡침칩칫칭카칵칸칼캄캅캇캉캐캑" +
            "캔캘캠캡캣캤캥캬캭컁커컥컨컫컬컴컵컷컸컹케켁켄켈켐켑켓켕켜켠켤켬켭켯켰켱켸코콕콘콜콤콥콧콩콰콱콴콸쾀쾅쾌쾡쾨쾰쿄쿠쿡쿤쿨쿰쿱쿳쿵쿼퀀퀄퀑퀘퀭퀴퀵퀸퀼큄큅큇큉큐큔큘큠크큭큰클큼큽킁키킥킨킬킴킵킷킹타탁탄" +
            "탈탉탐탑탓탔탕태택탠탤탬탭탯탰탱탸턍터턱턴털턺텀텁텃텄텅테텍텐텔템텝텟텡텨텬텼톄톈토톡톤톨톰톱톳통톺톼퇀퇘퇴퇸툇툉툐투툭툰툴툼툽툿퉁퉈퉜퉤튀튁튄튈튐튑튕튜튠튤튬튱트특튼튿틀틂틈틉틋틔틘틜틤틥티틱틴틸팀" +
            "팁팃팅파팍팎판팔팖팜팝팟팠팡팥패팩팬팰팸팹팻팼팽퍄퍅퍼퍽펀펄펌펍펏펐펑페펙펜펠펨펩펫펭펴편펼폄폅폈평폐폘폡폣포폭폰폴폼폽폿퐁퐈퐝푀푄표푠푤푭푯푸푹푼푿풀풂품풉풋풍풔풩퓌퓐퓔퓜퓟퓨퓬퓰퓸퓻퓽프픈플픔픕픗" +
            "피픽핀필핌핍핏핑하학한할핥함합핫항해핵핸핼햄햅햇했행햐향허헉헌헐헒험헙헛헝헤헥헨헬헴헵헷헹혀혁현혈혐협혓혔형혜혠혤혭호혹혼홀홅홈홉홋홍홑화확환활홧황홰홱홴횃횅회획횐횔횝횟횡효횬횰횹횻후훅훈훌훑훔훗훙훠" +
            "훤훨훰훵훼훽휀휄휑휘휙휜휠휨휩휫휭휴휵휸휼흄흇흉흐흑흔흖흗흘흙흠흡흣흥흩희흰흴흼흽힁히힉힌힐힘힙힛힝";
        public const string SerifHangulPick =
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAADAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "CCAAAAAAAAAAAAAAAAAAACCAAAAAAAAAAACCAAAAAAAAAAAAAAAAAAAAABBBBBAAAAABAAAADAAAAAAAABBAAAABBAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAEAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAABBBBAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAFAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAADAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
    }
}
