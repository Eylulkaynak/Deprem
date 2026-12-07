from unittest import TestCase
from unittest.mock import patch
from consent_mail import MailUnavailable, ParentMail


class MailTests(TestCase):
    def setUp(self):
        with patch.dict("os.environ", {"PARENT_SMTP_HOST": "smtp.example.test", "PARENT_SMTP_PORT": "587",
                                       "PARENT_SMTP_USER": "studio", "PARENT_SMTP_PASSWORD": "fixture",
                                       "PARENT_MAIL_FROM": "studio@example.test"}, clear=True):
            self.mail = ParentMail()

    def test_tls_notice_and_delayed_receipt(self):
        with patch("consent_mail.smtplib.SMTP") as smtp:
            client = smtp.return_value
            self.mail.send_code("parent@example.test", "progress", "ABCDEFGH")
            client.starttls.assert_called_once()
            client.login.assert_called_once_with("studio", "fixture")
            message = client.send_message.call_args.args[0]
            self.assertEqual(str(message["To"]), "parent@example.test")
            for expected in ("ABCDEFGH", "15 dakika", "LootBAG", "Gizlilik"):
                self.assertIn(expected, message.get_content())
            self.mail.send_receipt("parent@example.test", "race", 1000, "https://example.test/revoke")
            self.assertIn("https://example.test/revoke", client.send_message.call_args.args[0].get_content())

    def test_mail_cannot_expand_an_old_account_into_multiple_recipients(self):
        with patch("consent_mail.smtplib.SMTP") as smtp:
            with self.assertRaises(MailUnavailable):
                self.mail.send_code("one@example.test,two@example.test", "race", "TESTCODE")
            smtp.assert_not_called()

    def test_tls_auth_or_unconfigured_mail_fails_closed(self):
        with patch("consent_mail.smtplib.SMTP", side_effect=OSError):
            with self.assertRaises(MailUnavailable):
                self.mail.send_code("parent@example.test", "race", "TESTCODE")
        self.mail.password = ""
        self.assertFalse(self.mail.configured)
        with self.assertRaises(MailUnavailable):
            self.mail.send_code("parent@example.test", "race", "TESTCODE")
