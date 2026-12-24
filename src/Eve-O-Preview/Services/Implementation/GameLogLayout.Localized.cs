using System;

namespace EveOPreview.Services.Implementation
{
	// THE LOG LINES OF A CLIENT IN ANOTHER LANGUAGE: German, Spanish, French, Japanese, Korean, Russian and Chinese, for the same kinds of
	// line as the English patterns and with the same rules (GameLogLayout.cs, GameLogLayout.Status.cs). The English patterns come first,
	// and a log whose header is English never gets here (GameLogParser.Localized.cs).
	//
	// Every text is EVE's own, from its localization messages of build 3857798 (2026-12-17) with the message numbers below, none translated
	// here. Not checked against a log a client in that language wrote, and not verified either: that the markup, the colours and the tags
	// are the same in every language, as is assumed here.
	// Without a text of its own in EVE's messages: "The transport has not yet been connected", for which the English pattern stands.
	//
	// Header 59426, 59427. Local 239090, 78468, 246577, 247444. Jump 239314. Conduit Jump 583382, 583383. Lost connection 247949. Warp
	// scramble 258954, disruption 519384. Jam 517846, 517443, 517456, 517493. Neut 517454, 517492. Nosferatu 519046, 519047. Hit 285197,
	// 285198. Decloak 581232, 581395, 581396, 581419. Aggression 260094, 260097. Out of charges 259200, loading 259433. Autopilot 260333, 504759.
	// Invites 259613, 259615, 260379, 78278. Fleet 259616, 259617. Failed warp 258023, 258928, 256744, 260058, 258783. Bounty 517488, 567951.
	// Left out on purpose: 638427, the bare "Regrouping" of the pilot who gives the order (GameLogLayout.FleetRegroup).
	//
	// The slots in braces are GameLogWording's. The text is compared without its markup, spaces single, no full stop at the end.
	public static partial class GameLogLayout
	{
		// The phrases to try behind the English patterns: none for an English log, the one set of a log in another language, and all of them
		// for a log whose language no header told
		public static ReadOnlySpan<GameLogPhrases> PhrasesOf(GameLogLanguage language)
		{
			switch (language)
			{
				case GameLogLanguage.English:
					return default;
				case GameLogLanguage.Unknown:
					return Localized.All;
				default:
					return Localized.All.AsSpan(language - GameLogLanguage.German, 1);
			}
		}

		// A class of its own, so the sets are made when they are first asked for, which no line of an English log does
		private static class Localized
		{
			private static readonly GameLogPhrases German = new GameLogPhrases
			{
				Language = GameLogLanguage.German,
				Listener = "Empfänger",
				SessionStarted = "Sitzung gestartet",
				LocalSpeaker = "EVE-System",
				LocalName = "Lokal",
				Own = new[] { "Ihnen" },
				LocalChannel = Wordings("Chatkanal geändert zu {channel}"),
				Jump = Wordings("Springe von {object} nach {system}"),
				ConduitJump = Wordings(
					"Die Aktivierung eines Leitungsfelds bringt dich nach {system} und nimmt {any} mit",
					"Das von {object} aktivierte Leitungsfeld bringt dich nach {system}"),
				Disconnect = Wordings("Die Netzwerkkommunikation zwischen Ihrem Computer und dem EVE Online-Server wurde unterbrochen{tail}"),
				WarpScramble = Wordings("Warp-Unterbrechungsversuch von {source} gegen Sie!"),
				WarpDisruption = Wordings("Warp-Störversuch von {source} gegen Sie!"),
				EcmJammed = Wordings(
					"Sie wurden gestört von {any}",
					"Ihre Zielaufschaltung wurde unterbrochen von {any}",
					"Your Zielaufschaltung unterbrochen von {any}",
					"Your Zielaufschaltung unterbrochen by {any}"),
				EnergyNeutralized = Wordings("{energy} GJ Energie neutralisiert {any} - {any}"),
				EnergyDrained = Wordings("{energy} GJ Energie transferiert zu {any} - {any}", "{energy} GJ Energie transferiert von {any} - {any}"),
				HitTaken = Wordings("{number} von {any} - {any}"),
				HitDealt = Wordings("{number} nach {any} - {any}"),
				Decloak = Wordings("Ihr Tarnmodul wird aufgrund {any} deaktiviert"),
				AggressionDenied = Wordings(
					"Das Sprungtor verweigert Ihnen momentan die Erlaubnis zum Springen, da Sie sich vor kurzem aggressiv gezeigt haben",
					"Die Station verweigert Ihnen die Andockerlaubnis, weil Sie sich vor kurzem aggressiv gezeigt haben"),
				OutOfCharges = Wordings("{module} ist die Munition ausgegangen"),
				ModuleLoading = Wordings("Lade {object} in {object}. Dies wird ca. {any} dauern"),
				Autopilot = Wordings("Autopilot deaktiviert - Wegpunkt erreicht"),
				FleetInvite = Wordings("{pilot} möchte, dass Sie deren Flotte beitreten{tail}"),
				ConversationInvite = Wordings("{pilot} lädt Sie zu einem Gespräch ein"),
				FleetWarpFollow = Wordings("Folge {leader} in den Warp"),
				FleetRegroup = Wordings("Neugruppierung bei {leader}"),
				WarpBubbleBlocked = Wordings("Sie befinden sich innerhalb einer Warpunterbrechungszone{tail}"),
				WarpBlockedNotice = Wordings(
					"Sie können nicht in den Warpmodus eintreten, da sich {object} auf Ihrer Warproute befindet",
					"Sie können nicht warpen, während Sie getarnt sind",
					"Externe Faktoren verhindern, dass Ihr Warpantrieb und/oder Sprungantrieb auf diesen Befehl reagiert"),
				Bounty = Wordings("{isk} zur nächsten Kopfgeldzahlung hinzugefügt", "{isk} zur nächsten Kopfgeld-Auszahlung hinzugefügt{tail}")
			};

			private static readonly GameLogPhrases Spanish = new GameLogPhrases
			{
				Language = GameLogLanguage.Spanish,
				Listener = "Oyente",
				SessionStarted = "Sesión iniciada",
				LocalSpeaker = "Sistema EVE",
				LocalName = "Local",
				Own = new[] { "tu parte" },
				LocalChannel = Wordings("El canal ha cambiado a {channel}"),
				Jump = Wordings("Saltando de {object} a {system}"),
				ConduitJump = Wordings(
					"Al activar un campo de conducto, saltarás hasta {system} con {any}",
					"Un campo de conducto activado por {object} te llevará hasta {system}"),
				Disconnect = Wordings("Se ha interrumpido la comunicación de red entre tu ordenador y el servidor de EVE Online{tail}"),
				WarpScramble = Wordings("Intento de distorsión de warp de {source} a ti"),
				WarpDisruption = Wordings("Intento de disrupción de warp por parte de {source} hacia ti"),
				EcmJammed = Wordings("Te ha neutralizado {any}", "Tu fijación de objetivos se ha roto debido a {any}"),
				EnergyNeutralized = Wordings("{energy} GJ: energía neutralizada {any} - {any}"),
				EnergyDrained = Wordings("{energy} GJ de energía absorbida para {any} — {any}", "{energy} GJ de energía absorbida desde {any} — {any}"),
				HitTaken = Wordings("{number} de {any} - {any}"),
				HitDealt = Wordings("{number} a {any} - {any}"),
				Decloak = Wordings("Tu camuflaje se desactiva por {any}"),
				AggressionDenied = Wordings(
					"Debido a tus recientes actos hostiles, el portal estelar te impide saltar por el momento",
					"Por el momento, la estación revoca tu permiso de acoplamiento a causa de tus recientes actos hostiles"),
				OutOfCharges = Wordings("{module} se ha quedado sin cargas"),
				ModuleLoading = Wordings("{object} se está cargando en {object}. Tardará aproximadamente {any}"),
				Autopilot = Wordings("Piloto automático desactivado. Punto de ruta alcanzado"),
				FleetInvite = Wordings("{pilot} quiere que te unas a su flota{tail}"),
				ConversationInvite = Wordings("{pilot} quiere hablar contigo"),
				FleetWarpFollow = Wordings("Siguiendo a {leader} en warp"),
				FleetRegroup = Wordings("Reagrupándose con {leader}"),
				WarpBubbleBlocked = Wordings("Estás en una zona disruptora{tail}"),
				WarpBlockedNotice = Wordings(
					"No puedes warpear porque {object} se cruza con la ruta de warp",
					"No puedes warpear con la nave camuflada",
					"Los factores externos impiden que el motor de salto o de warp respondan a este comando"),
				Bounty = Wordings("Se ha añadido {isk} a la siguiente recompensa{tail}")
			};

			private static readonly GameLogPhrases French = new GameLogPhrases
			{
				Language = GameLogLanguage.French,
				Listener = "Auditeur",
				SessionStarted = "Session commencée",
				LocalSpeaker = "Système EVE",
				LocalName = "Local",
				Own = new[] { "vous" },
				LocalChannel = Wordings("Canal changé en {channel}"),
				Jump = Wordings("Saute de {object} à {system}"),
				ConduitJump = Wordings(
					"L'activation d'un champ de conduit vous propulse vers {system}, en emmenant {any} avec vous",
					"Un champ de conduit activé par {object} vous propulse vers {system}"),
				Disconnect = Wordings("La communication réseau entre votre ordinateur et le serveur EVE Online a été interrompue{tail}"),
				WarpScramble = Wordings("Tentative d'inhibition de warp par {source} contre vous !"),
				WarpDisruption = Wordings("Tentative de perturbation de warp par {source} contre vous !"),
				EcmJammed = Wordings(
					"Votre signal est brouillé par {any}",
					"Le verrouillage de vos cibles a été enrayé par un {any}",
					"Vos cibles verrouillées sont cassées by {any}"),
				EnergyNeutralized = Wordings(
					"{energy} GJ d'énergie neutralisée aux dépens de {any} - {any}",
					"{energy} GJ d'énergie neutralisée en faveur de {any} - {any}"),
				EnergyDrained = Wordings(
					"{energy} GJ d'énergie siphonnée en faveur de {any} - {any}",
					"{energy} GJ d'énergie siphonnée aux dépens de {any} - {any}"),
				HitTaken = Wordings("{number} de {any} - {any}"),
				HitDealt = Wordings("{number} à {any} - {any}"),
				Decloak = Wordings("Votre camouflage est désactivé par {any}", "Votre camouflage est désactivé à cause {any}"),
				AggressionDenied = Wordings(
					"Le portail stellaire vous interdit d'effectuer un saut pour l'instant en raison des actes récents d'agression dont vous êtes coupable",
					"La station vous interdit de vous amarrer pour l'instant en raison des actes récents d'agression dont vous êtes coupable"),
				OutOfCharges = Wordings("{module} est à court de charges"),
				ModuleLoading = Wordings("{object} : armement en cours dans votre {object}. Cela va prendre environ {any}"),
				Autopilot = Wordings("Pilotage automatique désactivé (L'étape a été atteinte)", "Pilote automatique désactivé - étape atteinte"),
				FleetInvite = Wordings("{pilot} souhaite que vous rejoigniez leur flotte{tail}", "{pilot} souhaite que vous rejoigniez sa flotte{tail}"),
				ConversationInvite = Wordings("{pilot} vous invite à prendre part à une conversation"),
				FleetWarpFollow = Wordings("Voler en warp derrière le leader, {leader}"),
				FleetRegroup = Wordings("Regroupement sous les ordres de : {leader}"),
				WarpBubbleBlocked = Wordings(
					"Vous êtes entré dans une zone de perturbation de warp{tail}",
					"Vous êtes entrée dans une zone de perturbation de warp{tail}"),
				WarpBlockedNotice = Wordings(
					"Vous ne pouvez pas passer en warp. En effet, le trajet de votre warp est coupé par cet objet : {object}",
					"Vous ne pouvez pas warper tant que votre vaisseau reste camouflé",
					"Des facteurs externes empêchent votre warp ou propulseur de warp de répondre à votre commande"),
				Bounty = Wordings("{isk} ajoutés à la prochaine prime", "{isk} ajoutés au montant de votre prochaine prime{tail}")
			};

			private static readonly GameLogPhrases Japanese = new GameLogPhrases
			{
				Language = GameLogLanguage.Japanese,
				Listener = "傍聴者",
				SessionStarted = "セッション開始",
				LocalSpeaker = "EVE システム",
				LocalName = "ローカル",
				Own = new[] { "あなた" },
				LocalChannel = Wordings("チャンネル名が{channel}に変更されました", "変更後のチャンネル名 :{channel}"),
				Jump = Wordings("{object}から{system}へジャンプ中"),
				ConduitJump = Wordings(
					"{system}へとジャンプする導管フィールドを起動中。同行者は{any}です",
					"{object}が起動した導管フィールドにより、あなたは{system}へとジャンプします"),
				Disconnect = Wordings("あなたのコンピューターとEVE Onlineのサーバーとのネットワーク通信が失敗しました{tail}"),
				WarpScramble = Wordings("ワープスクランブル 発信源:{source}対象:あなた！"),
				WarpDisruption = Wordings("ワープ妨害 発信源:{source}対象:あなた！"),
				EcmJammed = Wordings(
					"あなたは ジャミングされています 発信源:{any}",
					"あなたの ターゲットロックが解かれました 発信源:{any}",
					"あなたの ターゲットロックが解かれました 対象:{any}"),
				EnergyNeutralized = Wordings("{energy}GJのエネルギーが解放されました{any} - {any}", "{energy}GJ エネルギーニュートラライズ 対象:{any} - {any}"),
				EnergyDrained = Wordings("{energy}GJ エネルギードレイン 攻撃者:{any} - {any}", "{energy}GJ エネルギードレイン 対象:{any} - {any}"),
				// The same word both ways, so only the colour tells them apart
				HitTaken = Wordings("{number}から{any} - {any}"),
				HitDealt = Wordings("{number}から{any} - {any}"),
				Decloak = Wordings("{object}のパルスにより、クロークが解除されます", "付近の{object}に接近したため、クロークが解除されます"),
				AggressionDenied = Wordings(
					"スターゲートはジャンプ要請を拒否しました。あなたが最後に敵対行為をおこなってからまだ所定の時間が経過していません",
					"ステーションは入港要請を却下しました。あなたが最後に敵対行為をおこなってからまだ所定の時間が経過していません"),
				OutOfCharges = Wordings("{module}のチャージがなくなりました"),
				ModuleLoading = Wordings("{object} を {object} にロードしています。約 {any} 秒かかります"),
				Autopilot = Wordings("オートパイロット解除 - 経由地点に到達"),
				FleetInvite = Wordings("{pilot}があなたにフリートへの参加を要請しています。承諾しますか{tail}", "{pilot}がフリートに勧誘しています。受け入れますか{tail}"),
				ConversationInvite = Wordings("{pilot}があなたを個人会話に招待しています"),
				FleetWarpFollow = Wordings("{leader}の先導でワープします"),
				FleetRegroup = Wordings("{leader}を中心に集合します"),
				WarpBubbleBlocked = Wordings("ワープ妨害のゾーン内です{tail}"),
				WarpBlockedNotice = Wordings(
					"ワープ経路上に{object}があるため、ワープできません",
					"遮蔽したままではワープできません",
					"外部要因により、ワープドライブ（およびジャンプドライブ）がこのコマンドに反応できなくなっています"),
				Bounty = Wordings("{isk}を次回の懸賞金振り込みに追加", "{isk}が次回の賞金支払いに追加されました{tail}")
			};

			private static readonly GameLogPhrases Korean = new GameLogPhrases
			{
				Language = GameLogLanguage.Korean,
				Listener = "청취자",
				SessionStarted = "세션 시작됨",
				LocalSpeaker = "이브 시스템",
				LocalName = "지역",
				Own = new[] { "당신" },
				LocalChannel = Wordings("{channel} 채널로 변경", "채널 이름 변경됨 {channel}"),
				Jump = Wordings("점프 중 - {object} 출발, {system} 도착"),
				ConduitJump = Wordings(
					"전송 필드 활성화 시 {any}명의 인원과 함께 {system} 항성계로 이동합니다",
					"{object}에 의해 활성화된 전송 필드로 인해 {system} 항성계로 이동합니다"),
				Disconnect = Wordings("EVE Online 서버 네트워크 연결에 문제가 발생했습니다{tail}"),
				WarpScramble = Wordings("워프 스크램블 시도 시전자 - {source}, 대상 - 당신"),
				WarpDisruption = Wordings("워프 디스럽트 시도: 시전자 - {source}, 대상 - 당신"),
				EcmJammed = Wordings("재밍당함 - {any}", "{any}에 의해 당신의 타겟팅이 해제됨{tail}"),
				EnergyNeutralized = Wordings("{energy} GJ: 에너지 뉴트럴라이즈 - {any} - {any}"),
				EnergyDrained = Wordings("{energy} GJ: 에너지 흡수 당함 - {any} - {any}", "{energy} GJ: 에너지 흡수 - {any} - {any}"),
				HitTaken = Wordings("{number}의 피해를 {any}에 의해 입음 - {any}"),
				HitDealt = Wordings("{number}의 피해를 {any}에게 입힘 - {any}"),
				Decloak = Wordings(
					"{object}(소유주: {object})에서 발생한 펄스로 인해 클로킹이 해제됩니다",
					"{object}에서 발생한 펄스로 인해 클로킹이 해제됩니다",
					"{object}로 인해 클로킹이 해제됩니다"),
				AggressionDenied = Wordings(
					"최근 일으킨 적대적 행위로 인해 점프 요청이 거부되었습니다",
					"최근 일으킨 적대적 행위로 인해 도킹 요청이 거부되었습니다"),
				OutOfCharges = Wordings("{module}의 차지가 고갈되었습니다"),
				ModuleLoading = Wordings("{object}을(를) {object}에 탑재하는 중입니다. 약 {any} 가량 소요됩니다"),
				Autopilot = Wordings("오토파일럿 비활성화 - 웨이포인트 도착"),
				FleetInvite = Wordings("{pilot}은(는) 당신을 함대로 초대했습니다{tail}", "{pilot} 캡슐리어가 함대 가입을 요청했습니다{tail}"),
				ConversationInvite = Wordings("{pilot} 이(가) 대화에 초대했습니다"),
				FleetWarpFollow = Wordings("워프로 {leader}을(를) 따라가는 중"),
				FleetRegroup = Wordings("{leader}(으)로재집결 중"),
				WarpBubbleBlocked = Wordings("워프 디스럽션 지대 안에 있습니다{tail}"),
				WarpBlockedNotice = Wordings(
					"{object}이(가) 워프 경로와 교차하고 있기 때문에 워프할 수 없습니다",
					"클로킹 상태로 워프할 수 없습니다",
					"워프/점프 드라이브가 명령을 수행하지 못했습니다"),
				Bounty = Wordings("현상금 {isk} 지급", "{isk}가 다음 현상금에 추가됩니다{tail}")
			};

			private static readonly GameLogPhrases Russian = new GameLogPhrases
			{
				Language = GameLogLanguage.Russian,
				Listener = "Слушатель",
				SessionStarted = "Сеанс начат",
				LocalSpeaker = "Система EVE",
				LocalName = "Локальный",
				Own = new[] { "вы" },
				LocalChannel = Wordings("Канал изменен на {channel}"),
				Jump = Wordings("Осуществляется прыжок из {object} в {system}"),
				ConduitJump = Wordings(
					"При активации проводящего сигнала вы совершите гиперпрыжок в систему {system} и сможете взять с собой {any}",
					"Проводящий сигнал, активированный пилотом {object}, позволит вам совершить гиперпрыжок в систему {system}"),
				Disconnect = Wordings("Разорвано соединение между вашим компьютером и сервером EVE Online{tail}"),
				WarpScramble = Wordings("Попытка варп-глушения: источник {source}, цель вы!"),
				WarpDisruption = Wordings("Попытка варп-подавления: источник {source}, цель вы!"),
				EcmJammed = Wordings("Вы под действием помех сопровождению целей от {any}", "Ваше сопровождение целей прервано {any}"),
				EnergyNeutralized = Wordings("{energy} ГДж энергии нейтрализовано {any} - {any}"),
				EnergyDrained = Wordings("{energy} ГДж энергии извлечено и передано {any} - {any}", "{energy} ГДж энергии извлечено из {any} - {any}"),
				HitTaken = Wordings("{number} из {any} - {any}"),
				HitDealt = Wordings("{number} на {any} - {any}"),
				Decloak = Wordings("Маскировка выключается из-за импульса {any}", "Маскировка выключается: вы подлетели к объекту{tail}"),
				AggressionDenied = Wordings(
					"В разрешении на активацию ворот отказано — не истек срок действия наказания за агрессивные действия в отношении других пилотов",
					"Станция временно отказывает вам в разрешении на вход в док в связи с недавними актами агрессии"),
				OutOfCharges = Wordings("В {module} закончились заряды"),
				ModuleLoading = Wordings("{object}: осуществляется перезарядка (тип заряда — {object}); на выполнение этой процедуры уйдет {any}"),
				Autopilot = Wordings("Автопилот отключен — корабль прибыл в место назначения"),
				FleetInvite = Wordings("Пилот {pilot} приглашает вас присоединиться к его флоту{tail}", "{pilot} приглашает вас в свой флот{tail}"),
				ConversationInvite = Wordings("Пилот {pilot} запрашивает связь"),
				FleetWarpFollow = Wordings("Переход в варп-режим по приказу {leader}"),
				FleetRegroup = Wordings("Перегруппировка у {leader}"),
				WarpBubbleBlocked = Wordings("Ваш корабль находится в радиусе действия систем глушения варп-двигателей{tail}"),
				WarpBlockedNotice = Wordings(
					"Вы не можете перевести корабль в варп-режим, так как на расчетной траектории располагается {object}",
					"Варп-режим недоступен — работает система маскировки",
					"Из-за влияния внешних факторов варп-двигатель и/или гипердвигатель вашего корабля не реагирует на эту команду"),
				Bounty = Wordings("{isk} добавлено к следующей выплате вознаграждения", "{isk} добавлено к следующей награде за голову{tail}")
			};

			private static readonly GameLogPhrases Chinese = new GameLogPhrases
			{
				Language = GameLogLanguage.Chinese,
				Listener = "收听者",
				SessionStarted = "进程开始",
				LocalSpeaker = "EVE系统",
				LocalName = "本地",
				Own = new[] { "你试图跃迁扰频", "你试图跃迁扰断" },
				LocalChannel = Wordings("频道更换为{channel}"),
				Jump = Wordings("从{object}跳到{system}"),
				ConduitJump = Wordings("激活一个导管力场，将你与其他{any}跳跃到{system}", "{object}激活的导管力场将你跳跃到{system}"),
				Disconnect = Wordings("你的计算机已与EVE Online服务器断开网络通信{tail}"),
				WarpScramble = Wordings("来自 {source} 试图跃迁扰频 你！"),
				WarpDisruption = Wordings("{source} 试图跃迁扰断 你！"),
				EcmJammed = Wordings("{any}的{any}正在干扰你", "{any}的{any}令你的目标锁定丢失", "你的 目标锁定丢失 于 {any}"),
				EnergyNeutralized = Wordings("{energy} GJ能量中和{any} - {any}"),
				EnergyDrained = Wordings("{energy} GJ被吸取到{any} - {any}", "{energy} GJ被从{any}吸取 - {any}"),
				HitTaken = Wordings("{number}来自{any} - {any}"),
				HitDealt = Wordings("{number}对{any} - {any}"),
				Decloak = Wordings("由于{any}，你的隐形状态已解除"),
				AggressionDenied = Wordings(
					"由于你最近的攻击性行为，该星门目前拒绝你的跳跃请求",
					"由于你最近的攻击性行为，空间站目前拒绝你的停靠请求"),
				OutOfCharges = Wordings("{module}已没有弹药可用"),
				ModuleLoading = Wordings("正在将{object}载入{object}，预计于{any}后完成"),
				Autopilot = Wordings("自动导航关闭 - 到达航标点", "自动导航关闭——到达航标"),
				FleetInvite = Wordings("{pilot}希望你加入他们的舰队{tail}", "{pilot}邀请你加入舰队{tail}"),
				ConversationInvite = Wordings("{pilot}邀请你进行对话"),
				FleetWarpFollow = Wordings("跟随{leader}跃迁"),
				FleetRegroup = Wordings("重新集合在{leader}周围"),
				WarpBubbleBlocked = Wordings("你正处在跃迁干扰区域内{tail}"),
				WarpBlockedNotice = Wordings(
					"由于{object}正在截断你的跃迁路径，你无法进入跃迁",
					"隐形时无法跃迁",
					"有外部因素禁止你的跃迁引擎执行该指令"),
				Bounty = Wordings("{isk}添加到下一次赏金支付{tail}")
			};

			// In the order of GameLogLanguage
			public static readonly GameLogPhrases[] All =
			{
				German, Spanish, French, Japanese, Korean, Russian, Chinese
			};

			private static GameLogWording[] Wordings(params string[] patterns)
			{
				return Array.ConvertAll(patterns, pattern => new GameLogWording(pattern));
			}
		}
	}
}
