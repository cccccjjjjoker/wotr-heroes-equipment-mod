"""Offline integration checks. Run after python tools/wotr.py rebuild."""
import json
import os
from pathlib import Path
import sqlite3
import subprocess
import sys
import unittest
from unittest.mock import patch

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'tools'))
import wotr


class LocalIndex(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.game = wotr.DEFAULT_GAME.resolve()
        cls.db = sqlite3.connect(wotr.DB.as_uri() + '?mode=ro', uri=True)
        wotr.check_cache(cls.db, cls.game, True)

    @classmethod
    def tearDownClass(cls):
        cls.db.close()

    def query(self, mode, key, match=None):
        return '\n'.join(wotr.lookup(self.db, mode, key, match, 20))

    def test_api_members(self):
        self.assertIn('CriticalEdgeBonus { public get public set }',
                      self.query('api', 'RuleCalculateWeaponStats', 'Critical'))
        self.assertIn('IHealingHandler', self.query('member', 'HandleHealing', 'IHealingHandler'))
        self.assertIn('AddDamageResistanceBase  field  Public ContextValue Value',
                      self.query('api', 'AddDamageResistancePhysical', 'Value'))

    def test_linked_blueprints(self):
        uid = 'f1c0c50108025d546b2554674ea1c006'
        self.assertIn(uid, self.query('bp', '追击', 'Weapons/Enchantments'))
        self.assertIn('WeaponExtraAttack', self.query('bp', uid))
        self.assertIn(uid, self.query('component', 'WeaponExtraAttack'))
        self.assertIn('= true', next(wotr.field(self.db, self.game, uid, 'Components.0.Haste')))
        self.assertIn(uid, '\n'.join(wotr.mod_blueprints('Ashan_legions-war-horn', 'BuffEnchantAnyWeapon')))

    def test_metadata_reader(self):
        lines = list(wotr.read_il(self.db, self.game, 'AddUnitFeatureEquipment', 'OnActivate', 'SetSourceItem'))
        self.assertIn('SetSourceItem', lines[-1])
        self.assertTrue(all('SetSourceItem' in s for s in lines if s.startswith('IL_')))

    def test_locales(self):
        self.assertIn('Encyclopedia:Spell_Resistance', self.query('term', '法术抗力'))
        self.assertIn('enGB', self.query('term', 'Encyclopedia:Spell_Resistance'))
        self.assertIn('加速术', self.query('bp', 'HasteBuff'))

    def test_live_sources(self):
        self.assertIn('SetSourceItem', '\n'.join(wotr.topics('卸装')))
        self.assertIn('Driver.cs:', next(wotr.sources('SweepDynastyFeatures', 'Driver.cs')))
        self.assertIn('圣言先知', next(wotr.sets('圣言先知')))
        self.assertIn('T5 ', '\n'.join(wotr.items('潮汐法杖')))
        for tree in wotr.TREES:
            for item in wotr.load(tree / 'data/manifest.json')['items']:
                with self.subTest(slug=item['slug']):
                    rows = wotr.items(item['guid'])
                    self.assertIn(item['cn'], next(rows))
                    self.assertTrue((ROOT / next(rows).strip()).is_file())

    def test_stale_cache(self):
        before = json.loads(self.db.execute('SELECT inputs FROM meta').fetchone()[0])
        before['assets'][2] += 1
        with patch.object(wotr, 'fingerprint', return_value=before):
            with self.assertRaisesRegex(ValueError, 'assets'):
                wotr.check_cache(self.db, self.game, False)
        before['assets'][2] -= 1
        before['assembly'][3] = 'different hash'
        with patch.object(wotr, 'fingerprint', return_value=before):
            with self.assertRaisesRegex(ValueError, 'assembly'):
                wotr.check_cache(self.db, self.game, True)

    def test_type_id_visible(self):
        line = subprocess.check_output([sys.executable, str(wotr.TOOLS / 'wotr.py'), 'api',
                                        'AddUnitFeatureEquipment', '-n', '1'],
                                       env=dict(os.environ, PYTHONUTF8='1'), encoding='utf-8').splitlines()[0]
        self.assertRegex(line, r'TypeId=[0-9a-fA-F]{32}')
        self.assertLessEqual(len(line), 260)

    def test_cli_from_another_directory(self):
        result = subprocess.run([sys.executable, str(wotr.TOOLS / 'wotr.py'), 'api',
                                 'RuleCalculateWeaponStats', 'Critical', '-n', '2'],
                                cwd=ROOT / 'tests', env=dict(os.environ, PYTHONUTF8='1'),
                                capture_output=True, encoding='utf-8', check=True)
        self.assertEqual(3, len(result.stdout.splitlines()))
        self.assertIn('Critical', result.stdout)


if __name__ == '__main__':
    unittest.main()
