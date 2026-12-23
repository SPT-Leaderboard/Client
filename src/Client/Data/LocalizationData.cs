using System.Collections.Generic;

namespace SPTLeaderboard.Data;

public class LocalizationData
{
    public static Dictionary<string, string> Auth_PasswordIncorrect = new()
    {
        { "ch", "您的双重验证密码不正确。请登录您的 SPTLB 账户，并按照说明了解如何使用它。" },
        { "cz", "Vaše heslo pro dvoufázové ověření je nesprávné. Přihlaste se prosím ke svému účtu SPTLB a postupujte podle pokynů k jeho používání." },
        { "en", "Your 2FA password is incorrect. Please, login into your SPTLB account and follow instructions on how to use it." },
        { "fr", "Votre mot de passe d’authentification à deux facteurs est incorrect. Veuillez vous connecter à votre compte SPTLB et suivre les instructions pour savoir comment l’utiliser." },
        { "ge", "Ihr 2FA-Passwort ist falsch. Bitte melden Sie sich bei Ihrem SPTLB-Konto an und folgen Sie den Anweisungen zur Verwendung." },
        { "hu", "A 2FA jelszavad helytelen. Kérjük, jelentkezz be az SPTLB fiókodba, és kövesd a használatára vonatkozó utasításokat." },
        { "it", "La tua password 2FA non è corretta. Accedi al tuo account SPTLB e segui le istruzioni su come usarlo." },
        { "jp", "2FAパスワードが正しくありません。SPTLBアカウントにログインして、使用方法の案内に従ってください。" },
        { "kr", "2FA 비밀번호가 올바르지 않습니다. SPTLB 계정에 로그인한 후 사용 방법 안내를 따라 주세요." },
        { "pl", "Twoje hasło 2FA jest nieprawidłowe. Zaloguj się na swoje konto SPTLB i postępuj zgodnie z instrukcjami, jak z niego korzystać." },
        { "po", "Sua senha de 2FA está incorreta. Faça login na sua conta SPTLB e siga as instruções sobre como usá-la." },
        { "sk", "Vaše heslo 2FA je nesprávne. Prihláste sa prosím do svojho účtu SPTLB a postupujte podľa pokynov, ako ho používať." },
        { "es", "Tu contraseña de 2FA es incorrecta. Por favor, inicia sesión en tu cuenta de SPTLB y sigue las instrucciones sobre cómo usarla." },
        { "es-mx", "Tu contraseña de 2FA es incorrecta. Por favor, inicia sesión en tu cuenta de SPTLB y sigue las instrucciones sobre cómo usarla." },
        { "tu", "2FA şifreniz yanlış. Lütfen SPTLB hesabınıza giriş yapın ve nasıl kullanılacağına dair talimatları takip edin." },
        { "ru", "Ваш пароль 2FA неверный. Пожалуйста, войдите в свой аккаунт SPTLB и следуйте инструкциям по его использованию." },
        { "ro", "Parola ta 2FA este incorectă. Te rugăm să te autentifici în contul tău SPTLB și să urmezi instrucțiunile despre cum să îl folosești." }
    };

    public static Dictionary<string, string> Error_API_BANNED = new()
    {
        { "ch", "您因违反排行榜规则而被封禁" },
        { "cz", "Byli jste zabanováni za porušení pravidel žebříčku." },
        { "en", "You have been banned from Leaderboard. Contact administration for more info." },
        { "fr", "Vous avez été banni pour avoir enfreint les règles du classement." },
        { "ge", "Sie wurden wegen Verstoßes gegen die Bestenlistenregeln gesperrt." },
        { "hu", "Ki lettél tiltva a ranglista szabályainak megsértése miatt." },
        { "it", "Sei stato bannato per aver violato le regole della classifica." },
        { "jp", "ランキングのルール違反によりBANされました" },
        { "kr", "리더보드 규칙 위반으로 인해 이용이 제한되었습니다" },
        { "pl", "Zostałeś zbanowany za naruszenie zasad rankingu." },
        { "po", "Você foi banido por violar as regras da tabela de classificação." },
        { "sk", "Boli ste zabanovaní za porušenie pravidiel rebríčka." },
        { "es", "Has sido baneado por infringir las reglas del leaderboard." },
        { "es-mx", "Has sido baneado por violar las reglas del leaderboard." },
        { "tu", "Liderlik tablosu kurallarını ihlal ettiğiniz için yasaklandınız." },
        { "ru", "Вы были забанены за нарушение правил SPT Leaderboard." },
        { "ro", "Ai fost interzis pentru încălcarea regulilor clasamentului." }
    };
    
    public static Dictionary<string, string> Error_BANNED = new()
    {
        { "ch", "您因违反排行榜规则而被封禁" },
        { "cz", "Byli jste zabanováni za porušení pravidel žebříčku." },
        { "en", "You have been banned from Leaderboard. Contact administration for more info." },
        { "fr", "Vous avez été banni pour avoir enfreint les règles du classement." },
        { "ge", "Sie wurden wegen Verstoßes gegen die Bestenlistenregeln gesperrt." },
        { "hu", "Ki lettél tiltva a ranglista szabályainak megsértése miatt." },
        { "it", "Sei stato bannato per aver violato le regole della classifica." },
        { "jp", "ランキングのルール違反によりBANされました" },
        { "kr", "리더보드 규칙 위반으로 인해 이용이 제한되었습니다" },
        { "pl", "Zostałeś zbanowany za naruszenie zasad rankingu." },
        { "po", "Você foi banido por violar as regras da tabela de classificação." },
        { "sk", "Boli ste zabanovaní za porušenie pravidiel rebríčka." },
        { "es", "Has sido baneado por infringir las reglas del leaderboard." },
        { "es-mx", "Has sido baneado por violar las reglas del leaderboard." },
        { "tu", "Liderlik tablosu kurallarını ihlal ettiğiniz için yasaklandınız." },
        { "ru", "Вы были забанены за нарушение правил SPT Leaderboard." },
        { "ro", "Ai fost interzis pentru încălcarea regulilor clasamentului." }
    };
    
    public static Dictionary<string, string> Error_API_TOO_MUCH_REQUESTS = new()
    {
        { "ch", "您向API发送了太多请求。 稍后再试。" },
        { "cz", "Odeslali jste příliš mnoho požadavků na API. Zkuste to znovu později." },
        { "en", "You've sent too many requests to the API. Try again later." },
        { "fr", "Vous avez envoyé trop de demandes à l'API. Réessayez plus tard." },
        { "ge", "Sie haben zu viele Anfragen an die API gesendet. Versuchen Sie es später noch einmal." },
        { "hu", "Túl sok kérést küldött az API-nak. Próbálja újra később." },
        { "it", "Hai inviato troppe richieste all'API. Riprova più tardi." },
        { "jp", "APIに送信したリクエストが多すぎます。 後でもう一度やり直してください。" },
        { "kr", "너무 많은 요청을 보냈습니다. 나중에 다시 시도하십시오." },
        { "pl", "Wysłałeś zbyt wiele żądań do API. Spróbuj ponownie później." },
        { "po", "Você enviou muitas solicitações para a API. Tente novamente mais tarde." },
        { "sk", "Do API ste odoslali príliš veľa požiadaviek. Skúste to znova neskôr." },
        { "es", "Has enviado demasiadas solicitudes a la API. Inténtalo de nuevo más tarde." },
        { "es-mx", "Has enviado demasiadas solicitudes a la API. Inténtalo de nuevo más tarde." },
        { "tu", "API'ye çok fazla istek gönderdiniz. Daha sonra tekrar deneyin." },
        { "ru", "Вы отправили слишком много запросов к API. Попробуйте еще раз позже." },
        { "ro", "Ați trimis prea multe solicitări API. Încercați din nou mai târziu." }
    };
        
    public static Dictionary<string, string> Error_LA_TOS = new() // 699
    {
        { "ch", "排行榜条目被拒。违反许可协议/服务条款 1.2" },
        { "cz", "Záznam do žebříčku byl zamítnut. Porušení LA/TOS 1.2" },
        { "en", "Leaderboard entry denied due violation of LA/TOS 1.2." },
        { "fr", "Entrée au classement refusée. Violation du CLUF/CGU 1.2" },
        { "ge", "Eintrag in die Bestenliste abgelehnt. Verstoß gegen LA/TOS 1.2" },
        { "hu", "Ranglista-bejegyzés elutasítva. LA/TOS 1.2 megsértése" },
        { "it", "Inserimento in classifica negato. Violazione di LA/TOS 1.2" },
        { "jp", "リーダーボードへの登録が拒否されました。LA/TOS 1.2の違反" },
        { "kr", "리더보드 등록이 거부되었습니다. LA/TOS 1.2 위반" },
        { "pl", "Wpis do rankingu odrzucony. Naruszenie LA/TOS 1.2" },
        { "po", "Entrada na tabela negada. Violação do LA/TOS 1.2" },
        { "sk", "Záznam do rebríčka zamietnutý. Porušenie LA/TOS 1.2" },
        { "es", "Entrada al ranking denegada. Violación de LA/TOS 1.2" },
        { "es-mx", "Entrada al leaderboard denegada. Violación de LA/TOS 1.2" },
        { "tu", "Liderlik tablosuna giriş reddedildi. LA/TOS 1.2 ihlali" },
        { "ru", "Доступ к SPT Leaderboard отклонён. Нарушение LA/TOS 1.2" },
        { "ro", "Intrarea în clasament a fost refuzată. Încălcarea LA/TOS 1.2" }
    };
    
    public static Dictionary<string, string> Error_TokenMismatch = new() // 700
    {
        { "ch", "令牌不适用于当前资料。它可能正被其他玩家使用。" },
        { "cz", "Token neodpovídá aktuálnímu profilu. Možná jej používá jiný hráč." },
        { "en", "Current secret token does not match your profile on the Leaderboard. Make sure you have the same token as before." },
        { "fr", "Le jeton ne correspond pas au profil actuel. Il est peut-être utilisé par un autre joueur." },
        { "ge", "Das Token passt nicht zum aktuellen Profil. Es könnte von einem anderen Spieler verwendet werden." },
        { "hu", "A token nem illik a jelenlegi profilhoz. Lehet, hogy egy másik játékos használja." },
        { "it", "Il token non è valido per il profilo attuale. Potrebbe essere utilizzato da un altro giocatore." },
        { "jp", "トークンは現在のプロファイルに適していません。他のプレイヤーが使用している可能性があります。" },
        { "kr", "토큰이 현재 프로필에 적합하지 않습니다. 다른 플레이어가 사용 중일 수 있습니다." },
        { "pl", "Token nie pasuje do bieżącego profilu. Może być używany przez innego gracza." },
        { "po", "O token não corresponde ao perfil atual. Pode estar a ser utilizado por outro jogador." },
        { "sk", "Token nie je vhodný pre aktuálny profil. Možno ho používa iný hráč." },
        { "es", "El token no corresponde al perfil actual. Puede que lo esté usando otro jugador." },
        { "es-mx", "El token no es válido para el perfil actual. Es posible que otro jugador lo esté utilizando." },
        { "tu", "Belirteç mevcut profil için geçerli değil. Başka bir oyuncu tarafından kullanılıyor olabilir." },
        { "ru", "Токен не подходит для текущего профиля. Возможно, он используется другим игроком." },
        { "ro", "Tokenul nu este potrivit pentru profilul curent. Este posibil să fie folosit de un alt jucător." }
    };
    
    public static Dictionary<string, string> Error_TokenNotSafe = new() // 702
    {
        { "ch", "您的令牌被拒绝为不安全。请尝试另一个或重新生成。" },
        { "cz", "Váš token byl zamítnut jako nebezpečný. Zkuste jiný nebo jej znovu vygenerujte." },
        { "en", "Your token was marked as unsafe. Try a different secret token, or generate a new one." },
        { "fr", "Votre jeton a été rejeté comme non sécurisé. Essayez-en un autre ou générez-en un nouveau." },
        { "ge", "Ihr Token wurde als unsicher abgelehnt. Versuchen Sie einen anderen oder generieren Sie einen neuen." },
        { "hu", "A token elutasításra került, mert nem biztonságos. Próbáljon meg egy másikat, vagy generáljon egy újat." },
        { "it", "Il tuo token è stato rifiutato perché non sicuro. Prova un altro o generane uno nuovo." },
        { "jp", "トークンは安全でないため拒否されました。別のものを試すか、新しく生成してください。" },
        { "kr", "토큰이 안전하지 않아 거부되었습니다. 다른 토큰을 시도하거나 새로 생성하세요." },
        { "pl", "Twój token został odrzucony jako niebezpieczny. Spróbuj innego lub wygeneruj nowy." },
        { "po", "O seu token foi rejeitado por ser inseguro. Tente outro ou gere um novo." },
        { "sk", "Váš token bol odmietnutý ako nebezpečný. Skúste iný alebo ho vygenerujte znova." },
        { "es", "Tu token fue rechazado por ser inseguro. Prueba con otro o genera uno nuevo." },
        { "es-mx", "Tu token fue rechazado por motivos de seguridad. Intenta con otro o genera uno nuevo." },
        { "tu", "Belirteciniz güvensiz olarak reddedildi. Başka birini deneyin veya yeniden oluşturun." },
        { "ru", "Ваш токен отклонён как небезопасный. Попробуйте другой или сгенерируйте заново." },
        { "ro", "Tokenul dvs. a fost respins ca nesigur. Încercați altul sau generați unul nou." }
    };
    
    public static Dictionary<string, string> Error_UpdateMod = new() // 705
    {
        { "ch", "请更新模组到最新版本以提交结果。" },
        { "cz", "Aktualizujte prosím mod na nejnovější verzi pro odeslání výsledků." },
        { "en", "Please update the mod to the latest version to continue using Leaderboard." },
        { "fr", "Veuillez mettre à jour le mod vers la dernière version pour envoyer les résultats." },
        { "ge", "Bitte aktualisieren Sie die Mod auf die neueste Version, um Ergebnisse zu übermitteln." },
        { "hu", "Kérjük, frissítse a modot a legújabb verzióra az eredmények elküldéséhez." },
        { "it", "Aggiorna il mod all'ultima versione per inviare i risultati." },
        { "jp", "結果を送信するには、MODを最新バージョンに更新してください。" },
        { "kr", "결과를 제출하려면 모드를 최신 버전으로 업데이트하세요." },
        { "pl", "Zaktualizuj mod do najnowszej wersji, aby wysłać wyniki." },
        { "po", "Atualize o mod para a versão mais recente para enviar os resultados." },
        { "sk", "Aktualizujte mód na najnovšiu verziu pre odoslanie výsledkov." },
        { "es", "Actualiza el mod a la última versión para enviar los resultados." },
        { "es-mx", "Actualiza el mod a su última versión para poder enviar los resultados." },
        { "tu", "Sonuçları göndermek için lütfen modu en son sürüme güncelleyin." },
        { "ru", "Пожалуйста, обновите мод до последней версии для отправки результатов." },
        { "ro", "Vă rugăm să actualizați modul la cea mai recentă versiune pentru a trimite rezultatele." }
    };
    
    public static Dictionary<string, string> Error_ScavOnlyPublic = new() // 231
    {
        { "ch", "仅当启用公开资料时，才能记录SCAV突袭。" },
        { "cz", "Záznam SCAV nájezdu je dostupný pouze s veřejným profilem." },
        { "en", "SCAV raid submission is only available with a public profile enabled." },
        { "fr", "L'enregistrement d'un raid SCAV est disponible uniquement avec un profil public activé." },
        { "ge", "Das Einreichen eines SCAV-Raids ist nur mit aktiviertem öffentlichen Profil möglich." },
        { "hu", "A SCAV rajtaütések mentése csak nyilvános profil esetén elérhető." },
        { "it", "La registrazione del raid SCAV è disponibile solo con un profilo pubblico abilitato." },
        { "jp", "SCAVレイドの記録は、公開プロフィールが有効な場合にのみ可能です。" },
        { "kr", "SCAV 레이드는 공개 프로필이 활성화된 경우에만 기록할 수 있습니다." },
        { "pl", "Zapis rajdu SCAV jest dostępny tylko przy włączonym profilu publicznym." },
        { "po", "O registo de raides SCAV só está disponível com o perfil público ativado." },
        { "sk", "Záznam SCAV nájazdu je dostupný iba pri zapnutom verejnom profile." },
        { "es", "El registro de una incursión SCAV solo está disponible con el perfil público activado." },
        { "es-mx", "Solo se puede registrar una incursión SCAV si el perfil público está activado." },
        { "tu", "SCAV baskını kaydı yalnızca herkese açık profil etkinleştirildiğinde kullanılabilir." },
        { "ru", "Запись рейда за SCAV доступна только при включённом публичном профиле." },
        { "ro", "Înregistrarea raidului SCAV este disponibilă doar cu un profil public activat." }
    };
    
    public static Dictionary<string, string> Error_CharLimit = new() // 232
    {
        { "ch", "玩家名称过长。请在游戏设置中缩短。" },
        { "cz", "Jméno hráče je příliš dlouhé. Zkraťte ho v nastavení hry." },
        { "en", "Your player name is too long. Please shorten it in the game settings." },
        { "fr", "Le nom du joueur est trop long. Veuillez le raccourcir dans les paramètres du jeu." },
        { "ge", "Der Spielername ist zu lang. Bitte kürzen Sie ihn in den Spieleinstellungen." },
        { "hu", "A játékos neve túl hosszú. Rövidítse le a játék beállításaiban." },
        { "it", "Il nome del giocatore è troppo lungo. Accorcialo nelle impostazioni di gioco." },
        { "jp", "プレイヤー名が長すぎます。ゲーム設定で短くしてください。" },
        { "kr", "플레이어 이름이 너무 깁니다. 게임 설정에서 짧게 줄여주세요." },
        { "pl", "Nazwa gracza jest zbyt długa. Skróć ją w ustawieniach gry." },
        { "po", "O nome do jogador é muito longo. Reduza-o nas configurações do jogo." },
        { "sk", "Meno hráča je príliš dlhé. Skráťte ho v nastaveniach hry." },
        { "es", "El nombre del jugador es demasiado largo. Acórtalo en la configuración del juego." },
        { "es-mx", "El nombre del jugador es muy largo. Modifícalo desde la configuración del juego." },
        { "tu", "Oyuncu adı çok uzun. Lütfen oyun ayarlarından kısaltın." },
        { "ru", "Имя игрока слишком длинное. Укоротите его в настройках игры." },
        { "ro", "Numele jucătorului este prea lung. Vă rugăm să-l scurtați din setările jocului." }
    };
    
    public static Dictionary<string, string> Error_NsfwName = new() // 707
    {
        { "ch", "玩家名称包含禁止的字符或词语。请在游戏设置中修改。" },
        { "cz", "Jméno hráče obsahuje zakázané znaky nebo slova. Změňte ho v nastavení hry." },
        { "en", "Your player name contains forbidden characters or words. Please change it in the game settings." },
        { "fr", "Le nom du joueur contient des caractères ou mots interdits. Veuillez le modifier dans les paramètres du jeu." },
        { "ge", "Der Spielername enthält unzulässige Zeichen oder Wörter. Bitte ändern Sie ihn in den Spieleinstellungen." },
        { "hu", "A játékos neve tiltott karaktereket vagy szavakat tartalmaz. Módosítsa a játék beállításaiban." },
        { "it", "Il nome del giocatore contiene caratteri o parole vietati. Cambialo nelle impostazioni di gioco." },
        { "jp", "プレイヤー名に禁止されている文字または単語が含まれています。ゲーム設定で変更してください。" },
        { "kr", "플레이어 이름에 금지된 문자나 단어가 포함되어 있습니다. 게임 설정에서 이름을 변경하세요." },
        { "pl", "Nazwa gracza zawiera niedozwolone znaki lub słowa. Zmień ją w ustawieniach gry." },
        { "po", "O nome do jogador contém caracteres ou palavras proibidas. Altere-o nas configurações do jogo." },
        { "sk", "Meno hráča obsahuje zakázané znaky alebo slová. Zmeňte ho v nastaveniach hry." },
        { "es", "El nombre del jugador contiene caracteres o palabras prohibidas. Modifícalo en la configuración del juego." },
        { "es-mx", "El nombre del jugador tiene caracteres o palabras no permitidas. Cámbialo en la configuración del juego." },
        { "tu", "Oyuncu adı yasaklı karakterler veya kelimeler içeriyor. Lütfen oyun ayarlarından değiştirin." },
        { "ru", "Имя игрока содержит запрещённые символы или слова. Измените имя в настройках игры." },
        { "ro", "Numele jucătorului conține caractere sau cuvinte interzise. Vă rugăm să-l modificați din setările jocului." }
    };
    
    public static Dictionary<string, string> Error_DevItems = new()
    {
        { "ch", "检测到开发者物品。突袭数据将不会被上传。" },
        { "cz", "Byl u vás nalezen vývojářský předmět. Údaje z nájezdu nebudou odeslány." },
        { "en", "Developer item(s) detected. Your next raids will not be submitted to the Leaderboard. Please remove any restricted items from your inventory." },
        { "fr", "Un objet de développeur a été détecté. Les données du raid ne seront pas envoyées." },
        { "ge", "Ein Entwicklergegenstand wurde gefunden. Raid-Daten werden nicht gesendet." },
        { "hu", "Fejlesztői tárgyat észleltünk. A rajtaütés adatai nem kerülnek elküldésre." },
        { "it", "Oggetto sviluppatore rilevato. I dati del raid non verranno inviati." },
        { "jp", "開発者アイテムが検出されました。レイドデータは送信されません。" },
        { "kr", "개발자 아이템이 감지되었습니다. 레이드 데이터는 전송되지 않습니다." },
        { "pl", "Wykryto przedmiot dewelopera. Dane z rajdu nie zostaną wysłane." },
        { "po", "Item de desenvolvedor detectado. Os dados da incursão não serão enviados." },
        { "sk", "Bol zistený vývojársky predmet. Údaje z nájazdu nebudú odoslané." },
        { "es", "Se ha detectado un objeto de desarrollador. Los datos de la incursión no se enviarán." },
        { "es-mx", "Se detectó un objeto de desarrollador. Los datos del asalto no se enviarán." },
        { "tu", "Geliştirici öğesi tespit edildi. Baskın verileri gönderilmeyecek." },
        { "ru", "У вас обнаружен предмет разработчика. Данные рейда не будут отправлены." },
        { "ro", "A fost detectat un obiect de dezvoltator. Datele raidului nu vor fi trimise." }
    };
    
    public static Dictionary<string, string> Error_InvalidStats = new() // 711
    {
        { "ch", "检测到不合理的最大能量或最大水分值。突袭数据将不会被上传。" },
        { "cz", "Byla zjištěna nepřiměřeně vysoká maximální energie nebo hydratace. Údaje z nájezdu nebudou odeslány." },
        { "en", "Unreasonably high max energy or max hydration detected. Your next raids will not be submitted to the Leaderboard." },
        { "fr", "Énergie maximale ou hydratation maximale anormalement élevée détectée. Les données du raid ne seront pas envoyées." },
        { "ge", "Unangemessen hohe maximale Energie oder maximale Hydratation erkannt. Raid-Daten werden nicht gesendet." },
        { "hu", "Észlelhetetlenül magas maximális energia vagy maximális hidratáció észlelve. A rajtaütés adatai nem kerülnek elküldésre." },
        { "it", "Rilevata energia massima o idratazione massima irragionevolmente alta. I dati del raid non verranno inviati." },
        { "jp", "不合理に高い最大エネルギーまたは最大水分が検出されました。レイドデータは送信されません。" },
        { "kr", "비합리적으로 높은 최대 에너지 또는 최대 수분이 감지되었습니다. 레이드 데이터는 전송되지 않습니다." },
        { "pl", "Wykryto nieuzasadnione wysokie maksymalne energie lub nawodnienie. Dane z rajdu nie zostaną wysłane." },
        { "po", "Energia máxima ou hidratação máxima excessivamente alta detectada. Os dados da incursão não serão enviados." },
        { "sk", "Bola zistená neprimerane vysoká maximálna energia alebo hydratácia. Údaje z nájazdu nebudú odoslané." },
        { "es", "Se detectó energía máxima o hidratación máxima irrazonablemente alta. Los datos de la incursión no se enviarán." },
        { "es-mx", "Se detectó energía máxima o hidratación máxima irrazonablemente alta. Los datos del asalto no se enviarán." },
        { "tu", "Makul olmayan derecede yüksek maksimum enerji veya maksimum hidrasyon tespit edildi. Baskın verileri gönderilmeyecek." },
        { "ru", "Обнаружены необоснованно высокие значения максимальной энергии или максимальной гидратации. Данные рейда не будут отправлены." },
        { "ro", "A fost detectată energie maximă sau hidratare maximă nerezonabil de mare. Datele raidului nu vor fi trimise." }
    };

    public static Dictionary<string, string> Error_RaidTimeExceeded = new() // 712
    {
        { "ch", "排行榜条目被拒。您的突袭时间超过了地图时间限制。" },
        { "cz", "Záznam do žebříčku byl zamítnut. Vaše doba nájezdu překračuje časové limity mapy." },
        { "en", "Leaderboard entry denied. Your raidTime exceeds map time limits." },
        { "fr", "Entrée au classement refusée. Votre temps de raid dépasse les limites de temps de la carte." },
        { "ge", "Eintrag in die Bestenliste abgelehnt. Ihre Raidzeit überschreitet die Kartenzeitlimits." },
        { "hu", "Ranglista-bejegyzés elutasítva. A rajtaütési ideje meghaladja a térkép időkorlátait." },
        { "it", "Inserimento in classifica negato. Il tempo del tuo raid supera i limiti di tempo della mappa." },
        { "jp", "リーダーボードへの登録が拒否されました。あなたのレイド時間がマップの時間制限を超えています。" },
        { "kr", "리더보드 등록이 거부되었습니다. 레이드 시간이 맵 시간 제한을 초과했습니다." },
        { "pl", "Wpis do rankingu odrzucony. Twój czas rajdu przekracza limity czasowe mapy." },
        { "po", "Entrada na tabela negada. O seu tempo de raid excede os limites de tempo do mapa." },
        { "sk", "Záznam do rebríčka zamietnutý. Váš čas nájazdu prekročil časové limity mapy." },
        { "es", "Entrada al ranking denegada. Tu tiempo de incursión supera los límites de tiempo del mapa." },
        { "es-mx", "Entrada al leaderboard denegada. Tu tiempo de asalto excede los límites de tiempo del mapa." },
        { "tu", "Liderlik tablosuna giriş reddedildi. Baskın süreniz harita zaman limitlerini aşıyor." },
        { "ru", "Доступ к SPT Leaderboard отклонён. Время рейда превышает лимиты времени карты." },
        { "ro", "Intrarea în clasament a fost refuzată. Timpul tău de raid depășește limitele de timp ale hărții." }
    };

    public static Dictionary<string, string> Error_ConsoleCheatDetected = new() // 713
    {
        { "ch", "检测到控制台作弊。本次突袭将不会提交至排行榜。" },
        { "cz", "Byl detekován cheat z konzole. Nájezd nebude odeslán do žebříčku." },
        { "en", "Console cheat was detected. Raid will not submitted to Leaderboard." },
        { "fr", "Triche console détectée. Le raid ne sera pas envoyé au classement." },
        { "ge", "Konsolen-Cheat erkannt. Der Raid wird nicht an die Bestenliste übermittelt." },
        { "hu", "Konzol csalás észlelve. A rajtaütés nem kerül feltöltésre a ranglistára." },
        { "it", "Trucco da console rilevato. L'incursione non verrà inviata alla classifica." },
        { "jp", "コンソールチートが検出されました。レイドはリーダーボードに送信されません。" },
        { "kr", "콘솔 치트가 감지되었습니다. 레이드는 리더보드에 제출되지 않습니다." },
        { "pl", "Wykryto cheat z konsoli. Raid nie zostanie przesłany do rankingu." },
        { "po", "Trapaça por consola detetada. A incursão não será enviada para a tabela de classificação." },
        { "sk", "Bol detekovaný cheat z konzoly. Nájazd nebude odoslaný do rebríčka." },
        { "es", "Se detectó truco de consola. La incursión no se enviará al ranking." },
        { "es-mx", "Se detectó truco de consola. La incursión no se enviará al leaderboard." },
        { "tu", "Konsol hilesi tespit edildi. Baskın liderlik tablosuna gönderilmeyecek." },
        { "ru", "Обнаружен консольный чит. Рейд не будет отправлен в Leaderboard." },
        { "ro", "Tricou din consolă detectat. Raidul nu va fi trimis la clasament." }
    };
    
    public static Dictionary<string, string> Error_Capacity = new() //Error after check capacity storages violation
    {
        { "ch", "{0} 太大了。突袭数据将不会被发送。" },
        { "cz", "{0} je příliš velký. Údaje z nájezdu nebudou odeslány." },
        { "en", "{0} is too large. Your next raids will not be submitted to the Leaderboard." },
        { "fr", "{0} est trop grand. Les données du raid ne seront pas envoyées." },
        { "ge", "{0} ist zu groß. Raid-Daten werden nicht übermittelt." },
        { "hu", "{0} túl nagy. A rajtaütési adatok nem kerülnek elküldésre." },
        { "it", "{0} è troppo grande. I dati del raid non verranno inviati." },
        { "jp", "{0} が大きすぎます。レイドデータは送信されません。" },
        { "kr", "{0} 이(가) 너무 큽니다. 레이드 데이터가 전송되지 않습니다." },
        { "pl", "{0} jest zbyt duży. Dane z rajdu nie zostaną przesłane." },
        { "po", "{0} é muito grande. Os dados da incursão não serão enviados." },
        { "sk", "{0} je príliš veľký. Údaje z nájazdu nebudú odoslané." },
        { "es", "{0} es demasiado grande. Los datos de la incursión no se enviarán." },
        { "es-mx", "{0} es demasiado grande. Los datos del asalto no se enviarán." },
        { "tu", "{0} çok büyük. Baskın verileri gönderilmeyecek." },
        { "ru", "{0} слишком большой. Данные рейда не будут отправлены." },
        { "ro", "{0} este prea mare. Datele raidului nu vor fi trimise." }
    };
    
    public static Dictionary<string, string> AddCoin = new() //Message earn coin
    {
        { "ch", "突袭结束！已获得 {0} 排行榜金币" },     // Chinese
        { "cz", "Nájezd skončil! Získali jste {0} žebříčkových mincí" },     // Czech
        { "en", "Raid finished! You've earned {0} leaderboard coins" },     // English
        { "fr", "Raid terminé ! Vous avez gagné {0} pièces de classement" },     // French
        { "ge", "Überfall beendet! Du hast {0} Ranglisten-Münzen erhalten" },     // German
        { "hu", "A rajtaütés véget ért! Szereztél {0} ranglista érmét" },     // Hungarian
        { "it", "Raid concluso! Hai guadagnato {0} monete classifica" },     // Italian
        { "jp", "レイド終了！ {0} リーダーボードコインを獲得しました" },     // Japanese
        { "kr", "레이드 종료! {0} 리더보드 코인을 획득했습니다" },     // Korean
        { "pl", "Najazd zakończony! Zdobyłeś {0} monet rankingowych" },     // Polish
        { "po", "Raid concluído! Você ganhou {0} moedas de classificação" },     // Portuguese
        { "sk", "Nálet skončil! Získali ste {0} rebríčkových mincí" },     // Slovak
        { "es", "¡Raid terminado! Has ganado {0} monedas de clasificación" },     // Spanish (ES)
        { "es-mx", "¡Incursión terminada! Ganaste {0} monedas de clasificación" },     // Spanish (MX)
        { "tu", "Baskın bitti! {0} liderlik parası kazandınız" },     // Turkish
        { "ru", "Рейд окончен! Начислено {0} лидерборд коинов" },     // Russian
        { "ro", "Raid încheiat! Ai câștigat {0} monede de clasament" }     // Romanian
    };

    public static Dictionary<string, string> AddBattlePassXP = new() //Message earn xp
    {
        { "ch", "获得战斗通行证经验值: {0}" },     // Chinese
        { "cz", "Získáno BattlePass EXP: {0}" },     // Czech
        { "en", "Gained BattlePass EXP: {0}" },     // English
        { "fr", "EXP BattlePass gagné : {0}" },     // French
        { "ge", "BattlePass EXP erhalten: {0}" },     // German
        { "hu", "BattlePass EXP megszerzése: {0}" },     // Hungarian
        { "it", "EXP BattlePass ottenuto: {0}" },     // Italian
        { "jp", "バトルパスEXP獲得: {0}" },     // Japanese
        { "kr", "배틀패스 경험치 획득: {0}" },     // Korean
        { "pl", "Zdobyto BattlePass EXP: {0}" },     // Polish
        { "po", "EXP BattlePass ganho: {0}" },     // Portuguese
        { "sk", "Získané BattlePass EXP: {0}" },     // Slovak
        { "es", "EXP BattlePass obtenido: {0}" },     // Spanish (ES)
        { "es-mx", "EXP BattlePass obtenido: {0}" },     // Spanish (MX)
        { "tu", "BattlePass EXP kazanıldı: {0}" },     // Turkish
        { "ru", "Получено BattlePass EXP: {0}" },     // Russian
        { "ro", "EXP BattlePass câștigat: {0}" }     // Romanian
    };
    
    public static Dictionary<string, string> BannedMods = new() //Banned mods list label
    {
        { "ch", "被禁用的模组：{0}" },     // Chinese
        { "cz", "Zakázané mody: {0}" },     // Czech
        { "en", "Banned mods: {0}" },     // English
        { "fr", "Mods interdits : {0}" },     // French
        { "ge", "Verbotene Mods: {0}" },     // German
        { "hu", "Tiltott modok: {0}" },     // Hungarian
        { "it", "Mod vietati: {0}" },     // Italian
        { "jp", "禁止されたMOD：{0}" },     // Japanese
        { "kr", "금지된 모드: {0}" },     // Korean
        { "pl", "Zakazane mody: {0}" },     // Polish
        { "po", "Mods banidos: {0}" },     // Portuguese
        { "sk", "Zakázané mody: {0}" },     // Slovak
        { "es", "Mods prohibidos: {0}" },     // Spanish (ES)
        { "es-mx", "Mods prohibidos: {0}" },     // Spanish (MX)
        { "tu", "Yasaklı modlar: {0}" },     // Turkish
        { "ru", "Забаненные моды: {0}" },     // Russian
        { "ro", "Moduri interzise: {0}" }     // Romanian
    };

    public static Dictionary<string, string> PreRaid_Settings_Incorrect = new() //Incorrect Preraid settings
    {
        { "ch", "无法进入排行榜。禁止使用具有自定义预开荒设置的团队副本以获得优势：{0}" },    // Chinese
        { "cz", "Záznam v žebříčku nebyl odeslán. Neumožňujeme používat skupiny s vlastními předraídovými nastaveními k získání výhody: {0}" },   // Czech
        { "en", "Leaderboard entry is not submitted. Raids with custom pre-raid settings to gain advantage are not allowed: {0}" },    // English
        { "fr", "L'entrée au classement n'est pas enregistrée. Les raids avec des paramètres de pré-raid personnalisés pour obtenir un avantage ne sont pas autorisés : {0}" },    // French
        { "ge", "Der Eintrag in die Bestenliste wurde nicht erfasst. Raids mit benutzerdefinierten Vor-Raid-Einstellungen zum Erlangen eines Vorteils sind nicht gestattet: {0}" }, // German
        { "hu", "A ranglistába nem került. A kiemelt előkészítő beállításokkal rendelkező raidok, amelyek előnyt biztosítanak, nem engedélyezett: {0}" }, // Hungarian
        { "it", "Accesso alla classifica non confermato. Non sono ammessi raid con impostazioni pre-raid personalizzate per ottenere un vantaggio: {0}" },  // Italian
        { "jp", "ランキングへの参加は拒否されました。優位性を得るためのカスタム事前レイド設定を持つレイドは登録されません：{0}" }, // Japanese
        { "kr", "리더보드 참가 등록이 거부되었습니다. 이점을 얻기 위한 사용자 지정 사전 레이드 설정이 있는 레이드는 등록되지 않습니다: {0}" }, // Korean
        { "pl", "Brak wpisu do rankingów. Rajdy z niestandardowymi ustawieniami przedraidu w celu uzyskania przewagi nie są dozwolone: {0}" }, // Polish
        { "po", "Wejście do rankingu zostało odrzucone. Nie są dozwolone rajdy z niestandardowymi ustawieniami przedraidu w celu uzyskania przewagi: {0}" }, // Portuguese
        { "sk", "Účastník sa zdišlo do tabuľky. Raidy s prispôsobenými predraídovými nastaveniami na získanie výhody nie sú povolené: {0}" }, // Slovak
        { "es", "Acceso a la tabla de clasificación denegado. No se permiten incursiones con configuraciones de pre-raid personalizadas para obtener ventaja: {0}" }, // Spanish (ES)
        { "es-mx", "Acceso a la tabla de clasificación denegado. No se permiten incursiones con configuraciones de pre-raid personalizadas para obtener ventaja: {0}" }, // Spanish (MX)
        { "tu", "Tam ḥizzer dünlüü loḥâtes-s-səddâre. Lā yusmaḥ bil-ġarât dāti i‘dādāt mā qabla l-ġārate l-mukhaṣṣasa lil-ḥuṣûl ‘alā mīze: {0}" }, // Turkish
        { "ru", "Запись в лидербор не будет отправлен. Рейды с читерскими кастомными настройками запрещены: {0}" }, // Russian
        { "ro", "Accesul în clasament nu a fost înregistrat. Nu sunt permise raidurile cu setări personalizate pre-raid pentru a obține un avantaj: {0}" }   // Romanian
    };


    public static Dictionary<string, string> SelectSeasonal = new() //Character selection screen, first 5 launches
    {
        { "ch", "请选择 PVP 赛季角色以游玩 SPTLB。此提示仅在前 5 次启动时显示。" },     // Chinese
        { "cz", "PRO HRANÍ SE SPTLB VYBERTE SEZÓNNÍ PVP POSTAVU. TOTO UPOZORNĚNÍ SE ZOBRAZÍ JEN PŘI PRVNÍCH 5 SPUŠTĚNÍCH." },     // Czech
        { "en", "SELECT THE SEASONAL PVP CHARACTER TO PLAY WITH SPTLB. THIS WARNING ONLY APPEARS DURING THE FIRST 5 LAUNCHES." },     // English
        { "fr", "SÉLECTIONNEZ LE PERSONNAGE PVP SAISONNIER POUR JOUER AVEC SPTLB. CET AVERTISSEMENT N'APPARAÎT QU'AUX 5 PREMIERS LANCEMENTS." },     // French
        { "ge", "WÄHLE DEN SAISONALEN PVP-CHARAKTER, UM MIT SPTLB ZU SPIELEN. DIESE WARNUNG ERSCHEINT NUR BEI DEN ERSTEN 5 STARTS." },     // German
        { "hu", "AZ SPTLB HASZNÁLATÁHOZ VÁLASZD A SZEZONÁLIS PVP KARAKTERT. EZ A FIGYELMEZTETÉS CSAK AZ ELSŐ 5 INDÍTÁSKOR JELENIK MEG." },     // Hungarian
        { "it", "SELEZIONA IL PERSONAGGIO PVP STAGIONALE PER GIOCARE CON SPTLB. QUESTO AVVISO APPARE SOLO NEI PRIMI 5 AVVII." },     // Italian
        { "jp", "SPTLBでプレイするには、PVPシーズンキャラクターを選択してください。この警告は最初の5回の起動時のみ表示されます。" },     // Japanese
        { "kr", "SPTLB로 플레이하려면 PVP 시즌 캐릭터를 선택하세요. 이 경고는 처음 5회 실행 시에만 표시됩니다." },     // Korean
        { "pl", "WYBIERZ SEZONOWĄ POSTAĆ PVP, ABY GRAĆ Z SPTLB. TO OSTRZEŻENIE POJAWIA SIĘ TYLKO PRZY PIERWSZYCH 5 URUCHOMIENIACH." },     // Polish
        { "po", "SELECIONE O PERSONAGEM PVP SAZONAL PARA JOGAR COM O SPTLB. ESTE AVISO SÓ APARECE NAS PRIMEIRAS 5 INICIALIZAÇÕES." },     // Portuguese
        { "sk", "NA HRANIE SO SPTLB VYBERTE SEZÓNNU PVP POSTAVU. TOTO UPOZORNENIE SA ZOBRAZÍ LEN PRI PRVÝCH 5 SPUSTENIACH." },     // Slovak
        { "es", "SELECCIONA EL PERSONAJE PVP DE TEMPORADA PARA JUGAR CON SPTLB. ESTE AVISO SOLO APARECE EN LOS PRIMEROS 5 INICIOS." },     // Spanish (ES)
        { "es-mx", "SELECCIONA EL PERSONAJE PVP DE TEMPORADA PARA JUGAR CON SPTLB. ESTE AVISO SOLO APARECE EN LOS PRIMEROS 5 INICIOS." },     // Spanish (MX)
        { "tu", "SPTLB İLE OYNAMAK İÇİN SEZONLUK PVP KARAKTERİNİ SEÇİN. BU UYARI YALNIZCA İLK 5 AÇILIŞTA GÖRÜNÜR." },     // Turkish
        { "ru", "ВЫБЕРИТЕ СЕЗОННОГО PVP-ПЕРСОНАЖА, ЧТОБЫ ИГРАТЬ С SPTLB. ЭТО ПРЕДУПРЕЖДЕНИЕ ПОЯВЛЯЕТСЯ ТОЛЬКО ПРИ ПЕРВЫХ 5 ЗАПУСКАХ." },     // Russian
        { "ro", "SELECTEAZĂ PERSONAJUL PVP SEZONIER PENTRU A JUCA CU SPTLB. ACEST AVERTISMENT APARE DOAR LA PRIMELE 5 PORNIRI." }     // Romanian
    };

    public static Dictionary<string, string> SeasonalNeedsPve = new() //Tooltip of the locked seasonal character
    {
        { "ch", "无法选择赛季角色。请先创建 PVE 角色。" },     // Chinese
        { "cz", "SEZÓNNÍ POSTAVU NELZE VYBRAT. NEJPRVE PROSÍM VYTVOŘTE PVE POSTAVU." },     // Czech
        { "en", "YOU CAN'T SELECT THE SEASONAL CHARACTER. PLEASE CREATE A PVE CHARACTER FIRST." },     // English
        { "fr", "VOUS NE POUVEZ PAS SÉLECTIONNER LE PERSONNAGE SAISONNIER. VEUILLEZ D'ABORD CRÉER UN PERSONNAGE PVE." },     // French
        { "ge", "DU KANNST DEN SAISONALEN CHARAKTER NICHT WÄHLEN. BITTE ERSTELLE ZUERST EINEN PVE-CHARAKTER." },     // German
        { "hu", "NEM VÁLASZTHATOD A SZEZONÁLIS KARAKTERT. KÉRJÜK, ELŐBB HOZZ LÉTRE EGY PVE KARAKTERT." },     // Hungarian
        { "it", "NON PUOI SELEZIONARE IL PERSONAGGIO STAGIONALE. CREA PRIMA UN PERSONAGGIO PVE." },     // Italian
        { "jp", "シーズンキャラクターを選択できません。先にPVEキャラクターを作成してください。" },     // Japanese
        { "kr", "시즌 캐릭터를 선택할 수 없습니다. 먼저 PVE 캐릭터를 생성하세요." },     // Korean
        { "pl", "NIE MOŻESZ WYBRAĆ POSTACI SEZONOWEJ. NAJPIERW UTWÓRZ POSTAĆ PVE." },     // Polish
        { "po", "NÃO É POSSÍVEL SELECIONAR O PERSONAGEM SAZONAL. CRIE PRIMEIRO UM PERSONAGEM PVE." },     // Portuguese
        { "sk", "SEZÓNNU POSTAVU NIE JE MOŽNÉ VYBRAŤ. NAJPRV PROSÍM VYTVORTE PVE POSTAVU." },     // Slovak
        { "es", "NO PUEDES SELECCIONAR EL PERSONAJE DE TEMPORADA. CREA PRIMERO UN PERSONAJE PVE." },     // Spanish (ES)
        { "es-mx", "NO PUEDES SELECCIONAR EL PERSONAJE DE TEMPORADA. CREA PRIMERO UN PERSONAJE PVE." },     // Spanish (MX)
        { "tu", "SEZONLUK KARAKTERİ SEÇEMEZSİNİZ. LÜTFEN ÖNCE BİR PVE KARAKTERİ OLUŞTURUN." },     // Turkish
        { "ru", "ВЫ НЕ МОЖЕТЕ ВЫБРАТЬ СЕЗОННОГО ПЕРСОНАЖА. ПОЖАЛУЙСТА, СНАЧАЛА СОЗДАЙТЕ PVE-ПЕРСОНАЖА." },     // Russian
        { "ro", "NU POȚI SELECTA PERSONAJUL SEZONIER. TE RUGĂM SĂ CREEZI MAI ÎNTÂI UN PERSONAJ PVE." }     // Romanian
    };

    // Template for translating
    // public static Dictionary<string, string> TEMPLATE = new Dictionary<string, string>
    // {
    //     { "ch", "" },     // Chinese
    //     { "cz", "" },     // Czech
    //     { "en", "" },     // English
    //     { "fr", "" },     // French
    //     { "ge", "" },     // German
    //     { "hu", "" },     // Hungarian
    //     { "it", "" },     // Italian
    //     { "jp", "" },     // Japanese
    //     { "kr", "" },     // Korean
    //     { "pl", "" },     // Polish
    //     { "po", "" },     // Portuguese
    //     { "sk", "" },     // Slovak
    //     { "es", "" },     // Spanish (ES)
    //     { "es-mx", "" },     // Spanish (MX)
    //     { "tu", "" },     // Turkish
    //     { "ru", "" },     // Russian
    //     { "ro", "" }     // Romanian
    // };
}
