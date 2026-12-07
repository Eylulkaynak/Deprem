"""Transactional mail for one feature at a time. No child profile is sent to the mail service."""
from datetime import datetime, timezone
from email.errors import HeaderParseError
from email.headerregistry import Address
from email.message import EmailMessage
import os
import smtplib
import ssl


CODE_TTL = 15 * 60
FOLLOW_UP_DELAY = 24 * 3600
POLICY = "https://deprem.lootbagstudios.net/belgeler/gizlilik.html"
SUPPORT = "contact@lootbagstudios.net"
TITLES = {"progress": "İlerleme paylaşımı", "race": "Arkadaş yarışı"}
DETAILS = {
    "progress": "Çocuğun cihazındaki profil adı, ders özeti, yıldızları, etkinlik tarihleri ve tekrar konuları LootBAG sunucusunda saklanır. Özeti yalnızca izin veren veli hesabı görebilir.",
    "race": "LootBAG yarış hesabını, oyun hareketlerini ve puanları işler. Özel odaya kodla giren iki oyuncu o yarıştaki durumu ve puanı görür. Diğer oyuncular çocuğun profil adını, kalıcı hesabını veya iletişim bilgisini göremez.",
}


class MailUnavailable(Exception):
    pass


class ParentMail:
    def __init__(self):
        self.host = os.environ.get("PARENT_SMTP_HOST", "").strip()
        self.port = os.environ.get("PARENT_SMTP_PORT", "587")
        self.sender = os.environ.get("PARENT_MAIL_FROM", "").strip()
        self.user = os.environ.get("PARENT_SMTP_USER", "")
        self.password = os.environ.get("PARENT_SMTP_PASSWORD", "")

    @property
    def configured(self):
        return bool(self.host and self.sender and self.port.isdigit() and 0 < int(self.port) <= 65535
                    and self.user and self.password)

    def deliver(self, recipient, subject, body):
        if not self.configured:
            raise MailUnavailable()
        try:
            # Older account rows may precede validation at signup. Never expand a stored address into a recipient list.
            address = Address(addr_spec=recipient)
            if not address.domain or not address.username:
                raise MailUnavailable()
            message = EmailMessage()
            message["From"] = Address(addr_spec=self.sender)
            message["To"], message["Subject"] = address, subject
            message.set_content(body)
            context = ssl.create_default_context()
            port = int(self.port)
            client = (smtplib.SMTP_SSL(self.host, port, timeout=8, context=context) if port == 465
                      else smtplib.SMTP(self.host, port, timeout=8))
            with client:
                if port != 465:
                    client.starttls(context=context)
                client.login(self.user, self.password)
                client.send_message(message, to_addrs=[address.addr_spec])
        except (smtplib.SMTPException, OSError, ValueError, HeaderParseError) as error:
            raise MailUnavailable() from error

    def send_code(self, recipient, scope, code):
        self.deliver(recipient, f"Deprem Kahramanları · {TITLES[scope]} için veli izni",
                     f"Deprem Kahramanları veli hesabınızdan bir çocuk profili için {TITLES[scope]} istendi.\n\n"
                     f"{DETAILS[scope]}\n\nYalnızca çocuğun velisi veya yasal temsilcisiyseniz ve bu özelliği açmak istiyorsanız, "
                     f"15 dakika içinde oyunun veli paneline bu kodu girip izin verin: {code}\n\n"
                     "Yanıt vermezseniz özellik açılmaz. Dersler ve tek kişilik oyunlar kullanılabilir. İzin çocuğun cihazında kullanılırsa ertesi gün geri alma bağlantısı gönderilir. "
                     "İzni veli panelinden geri alabilir, paylaşılan verileri sildirebilirsiniz.\n"
                     f"Yayıncı ve iletişim: LootBAG Studios · {SUPPORT}\nODTÜ KALTEV, ZK-20, Kalkanlı, Güzelyurt 99738, Mersin 10, Türkiye\nGizlilik: {POLICY}")

    def send_receipt(self, recipient, scope, approved_at, revoke_url):
        day = datetime.fromtimestamp(approved_at, timezone.utc).strftime("%d.%m.%Y")
        self.deliver(recipient, f"Deprem Kahramanları · {TITLES[scope]} izni hakkında",
                     f"{day} tarihinde veli hesabınızdan {TITLES[scope]} için izin verildi.\n\n{DETAILS[scope]}\n\n"
                     f"Bu izni siz vermediyseniz veya artık istemiyorsanız bu bağlantıdan geri alabilirsiniz:\n{revoke_url}\n"
                     f"İzni oyun içindeki veli panelinden de kaldırabilirsiniz.\nLootBAG Studios · {SUPPORT}\n{POLICY}")
